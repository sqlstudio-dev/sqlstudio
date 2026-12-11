/*
 * Copyright (c) 2026 dev4fun. All rights reserved.
 */

// Stephen Toub
// stoub@microsoft.com

using System;
using System.Collections.Generic;
using System.Text;
using System.Threading;

namespace Aga.Controls.Threading
{
	public class AbortableThreadPool
	{
		private LinkedList<WorkItem> _callbacks = new LinkedList<WorkItem>();
		private Dictionary<WorkItem, Thread> _threads = new Dictionary<WorkItem, Thread>();

		public WorkItem QueueUserWorkItem(WaitCallback callback)
		{
			return QueueUserWorkItem(callback, null);
		}

		public WorkItem QueueUserWorkItem(WaitCallback callback, object state)
		{
			if (callback == null) throw new ArgumentNullException("callback");

			WorkItem item = new WorkItem(callback, state, ExecutionContext.Capture());
			lock (_callbacks)
			{
				_callbacks.AddLast(item);
			}
			ThreadPool.QueueUserWorkItem(new WaitCallback(HandleItem));
			return item;
		}

		private void HandleItem(object ignored)
		{
			WorkItem item = null;
			try
			{
				lock (_callbacks)
				{
					if (_callbacks.Count > 0)
					{
						item = _callbacks.First.Value;
						_callbacks.RemoveFirst();
					}
					if (item == null)
						return;
					_threads.Add(item, Thread.CurrentThread);

				}
				item.CancellationToken.ThrowIfCancellationRequested();
				if (item.Context == null)
					item.Callback(item.State);
				else
					ExecutionContext.Run(item.Context,
						delegate { item.Callback(item.State); }, null);
			}
			catch (OperationCanceledException) when (item != null && item.CancellationToken.IsCancellationRequested)
			{
				// Cancellation is observed at safe checkpoints in the callback, never by
				// aborting a thread-pool thread while it may hold a lock or use a model.
			}
			finally
			{
				lock (_callbacks)
				{
					if (item != null)
						_threads.Remove(item);
				}
			}
		}

		public bool IsMyThread(Thread thread)
		{
			lock (_callbacks)
			{
				foreach (Thread t in _threads.Values)
				{
					if (t == thread)
						return true;
				}
				return false;
			}
		}

		public WorkItemStatus Cancel(WorkItem item, bool allowAbort)
		{
			if (item == null)
				throw new ArgumentNullException("item");
			lock (_callbacks)
			{
				LinkedListNode<WorkItem> node = _callbacks.Find(item);
				if (node != null)
				{
					_callbacks.Remove(node);
					item.RequestCancellation();
					return WorkItemStatus.Queued;
				}
				else if (_threads.ContainsKey(item))
				{
					if (allowAbort)
						item.RequestCancellation();
					// The callback remains executing until it observes cancellation.
					return WorkItemStatus.Executing;
				}
				else
					return WorkItemStatus.Completed;
			}
		}

		public void CancelAll(bool allowAbort)
		{
			lock (_callbacks)
			{
				_callbacks.Clear();
				if (allowAbort)
				{
					foreach (WorkItem item in _threads.Keys)
						item.RequestCancellation();
				}
			}
		}

		/// <summary>
		/// Called by cancellable callbacks between model operations. The allowAbort
		/// parameters now request cooperative cancellation of executing callbacks.
		/// </summary>
		public void ThrowIfCancellationRequested()
		{
			lock (_callbacks)
			{
				foreach (KeyValuePair<WorkItem, Thread> entry in _threads)
					if (entry.Value == Thread.CurrentThread)
						entry.Key.CancellationToken.ThrowIfCancellationRequested();
			}
		}
	}
}
