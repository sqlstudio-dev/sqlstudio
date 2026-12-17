// Copyright (c) 2026 dev4fun. Licensed under GPL-2.0.
using System;
using System.ComponentModel;
using System.Collections;
using System.Collections.Generic;
using System.Drawing;
using System.Windows.Forms;
using System.Threading;
using Aga.Controls.Threading;
using Aga.Controls.Tree;
using MySQL.Utilities;

internal static class Net10UiCompatibilitySmoke
{
  private static void Check(bool condition, string message)
  {
    if (!condition)
      throw new Exception(message);
  }

  private static void CheckImageList()
  {
    using (var images = new ImageList { ColorDepth = ColorDepth.Depth32Bit, ImageSize = new Size(4, 4) })
    {
      using (var source = new Bitmap(4, 4))
      {
        using (var graphics = Graphics.FromImage(source))
          graphics.Clear(Color.Transparent);
        source.SetPixel(0, 0, Color.Red);
        source.SetPixel(0, 3, Color.Blue);
        Check(ImageListHelper.Add(source, images) == 0, "First image index");
        Check(source.GetPixel(0, 0).ToArgb() == Color.Red.ToArgb(), "Source image is not flipped or modified");
      }

      // The C++ icon manager still invokes this method before assigning each key.
      ImageListHelper.RestoreImageInfo(images);
      images.Images.SetKeyName(0, "first");
      Check(images.Images.Count == 1 && images.Images.Keys.Count == 1, "Image metadata has one entry per image");
      Check(images.Images.IndexOfKey("first") == 0, "Native caller can assign and find the image key");
      using (var copy = (Bitmap)images.Images[0])
      {
        Check(copy.GetPixel(0, 0).ToArgb() == Color.Red.ToArgb(), "Image top pixel and lifetime preserved");
        Check(copy.GetPixel(0, 3).ToArgb() == Color.Blue.ToArgb(), "Image bottom pixel is not flipped");
        Check(copy.GetPixel(3, 0).A == 0, "Image transparency preserved");
      }

      using (var large = new Bitmap(8, 8))
      {
        using (var graphics = Graphics.FromImage(large))
          graphics.Clear(Color.Lime);
        Check(ImageListHelper.Add(large, images) == 1, "Adding after native handle creation returns next index");
        Check(large.Size == new Size(8, 8), "Resize leaves source dimensions unchanged");
      }
      ImageListHelper.RestoreImageInfo(images);
      images.Images.SetKeyName(1, "second");
      Check(images.Images.Keys.Count == 2 && images.Images.IndexOfKey("second") == 1, "Subsequent image keys stay in sync");
      using (var copy = (Bitmap)images.Images[1])
      {
        Check(copy.Size == images.ImageSize, "Images resize to image-list dimensions");
        Check(copy.GetPixel(1, 1).ToArgb() == Color.Lime.ToArgb(), "Resized bitmap survives disposal of source");
      }
    }
  }

  private static void CheckLocalVisibility()
  {
    // This is the public descriptor used by the native view wrapper. Unlike Visible,
    // it must distinguish a locally hidden control from a hidden ancestor.
    var visibility = TypeDescriptor.GetProperties(typeof(Control))["Visible"];
    using (var parent = new Panel())
    using (var child = new Panel())
    using (var grandchild = new Button())
    {
      parent.Controls.Add(child);
      child.Controls.Add(grandchild);
      parent.Visible = false;
      var handle = grandchild.Handle;
      Check(!grandchild.Visible, "Hidden ancestor affects effective visibility");
      Check(!visibility.ShouldSerializeValue(grandchild), "Default local visibility stays true under hidden ancestor");
      grandchild.Visible = false;
      Check(visibility.ShouldSerializeValue(grandchild), "Explicit local hide is detected under hidden ancestor");
      grandchild.Visible = true;
      Check(!visibility.ShouldSerializeValue(grandchild), "Explicit local show is detected under hidden ancestor");
      parent.Visible = true;
      Check(grandchild.Visible, "Showing ancestor reveals locally visible child");
      child.Visible = false;
      Check(!grandchild.Visible && !visibility.ShouldSerializeValue(grandchild), "Nested hidden parent preserves child's local state");
      grandchild.Visible = false;
      child.Visible = true;
      Check(!grandchild.Visible && visibility.ShouldSerializeValue(grandchild), "Explicitly hidden child stays hidden when parent shows");
    }
  }

  private static void CheckThreadPoolCancellation()
  {
    var pool = new AbortableThreadPool();
    using (var started = new ManualResetEventSlim())
    using (var resume = new ManualResetEventSlim())
    using (var finished = new ManualResetEventSlim())
    {
      bool continued = false;
      var work = pool.QueueUserWorkItem(delegate
      {
        try
        {
          started.Set();
          resume.Wait();
          pool.ThrowIfCancellationRequested();
          continued = true;
        }
        finally { finished.Set(); }
      });
      Check(started.Wait(5000), "Cancellable callback starts");
      Check(pool.Cancel(work, false) == WorkItemStatus.Executing, "Non-aborting cancel leaves running callback executing");
      Check(pool.Cancel(work, true) == WorkItemStatus.Executing, "Cancellation does not abort a running thread");
      resume.Set();
      Check(finished.Wait(5000), "Cancelled callback runs cleanup");
      Check(!continued, "Cancellation stops callback at checkpoint");
      Check(SpinWait.SpinUntil(() => pool.Cancel(work, false) == WorkItemStatus.Completed, 5000), "Cancelled work is removed after cleanup");
    }

    using (var started = new CountdownEvent(2))
    using (var resume = new ManualResetEventSlim())
    using (var finished = new CountdownEvent(2))
    {
      int continued = 0;
      WaitCallback callback = delegate
      {
        try
        {
          started.Signal();
          resume.Wait();
          pool.ThrowIfCancellationRequested();
          Interlocked.Increment(ref continued);
        }
        finally { finished.Signal(); }
      };
      pool.QueueUserWorkItem(callback);
      pool.QueueUserWorkItem(callback);
      Check(started.Wait(5000), "Multiple cancellable callbacks start");
      pool.CancelAll(true);
      resume.Set();
      Check(finished.Wait(5000) && continued == 0, "CancelAll stops each running callback cooperatively");
    }

    using (var finished = new ManualResetEventSlim())
    {
      // Suppressed context capture returns null and is a valid caller configuration.
      using (ExecutionContext.SuppressFlow())
        pool.QueueUserWorkItem(delegate { finished.Set(); });
      Check(finished.Wait(5000), "Pool accepts later work with suppressed execution context");
    }
  }

  private sealed class BlockingTreeModel : TreeModelBase, IDisposable
  {
    public readonly ManualResetEventSlim Started = new ManualResetEventSlim();
    public readonly ManualResetEventSlim Resume = new ManualResetEventSlim();
    public readonly ManualResetEventSlim Finished = new ManualResetEventSlim();

    public override IEnumerable GetChildren(TreePath path)
    {
      if (path.IsEmpty())
      {
        yield return "branch";
        yield break;
      }
      try
      {
        Started.Set();
        if (!Resume.Wait(10000))
          throw new TimeoutException("Blocked tree model was not released");
        yield return "stale-child";
      }
      finally { Finished.Set(); }
    }

    public override bool IsLeaf(TreePath path) { return path.LastNode as string == "stale-child"; }
    public void Dispose() { Started.Dispose(); Resume.Dispose(); Finished.Dispose(); }
  }

  private sealed class ReplacementTreeModel : TreeModelBase
  {
    public bool SawStaleNode;
    public override IEnumerable GetChildren(TreePath path)
    {
      if (path.IsEmpty())
        yield return "replacement";
    }
    public override bool IsLeaf(TreePath path)
    {
      SawStaleNode |= path.LastNode as string == "stale-child";
      return true;
    }
  }

  private static void CheckTreeModelReplacement()
  {
    var pending = new List<BlockingTreeModel>();
    var oldNodes = new List<TreeNodeAdv>();
    using (var tree = new TreeViewAdv { LoadOnDemand = true })
    {
      // Create an actual handle so background completion has to use the normal UI
      // dispatch path. Keep several model enumerators blocked across rapid switches.
      var handle = tree.Handle;
      try
      {
        for (int i = 0; i < 4; i++)
        {
          var model = new BlockingTreeModel();
          pending.Add(model);
          tree.AsyncExpanding = false;
          tree.Model = model;
          var node = tree.Root.Nodes[0];
          oldNodes.Add(node);
          tree.AsyncExpanding = true;
          node.IsExpanded = true;
          Check(model.Started.Wait(5000), "Background expansion enters blocking model");
        }

        var replacement = new ReplacementTreeModel();
        tree.AsyncExpanding = false;
        tree.Model = replacement;
        foreach (var model in pending)
          model.Resume.Set();
        foreach (var model in pending)
          Check(SpinWait.SpinUntil(() => { Application.DoEvents(); return model.Finished.IsSet; }, 5000), "Cancelled model enumerator is released");
        Check(SpinWait.SpinUntil(() => { Application.DoEvents(); return oldNodes.TrueForAll(node => !node.IsExpanded); }, 5000), "Cancelled nodes reset expansion state for a later retry");
        Check(!replacement.SawStaleNode, "Cancelled loads never query replacement model with stale nodes");
        Check(tree.Root.Nodes.Count == 1 && (string)tree.Root.Nodes[0].Tag == "replacement", "Old background results cannot enter replacement tree");
        Check(oldNodes.TrueForAll(node => !node.IsExpandingNow), "All cancelled expansion indicators are cleared");
      }
      finally
      {
        tree.AbortBackgroundExpandingThreads();
        foreach (var model in pending)
        {
          model.Resume.Set();
          if (model.Finished.Wait(10000))
            model.Dispose();
        }
      }
    }
  }

  [STAThread]
  private static int Main(string[] args)
  {
    try
    {
      if (args.Length != 0)
      {
        if (args.Length != 2 || args[0] != "--interop-dir")
          throw new ArgumentException("Usage: UiCompatibilityTests [--interop-dir <SqlStudio binary directory>]");
        return Net10InteropCompatibilitySmoke.Run(args[1]);
      }
      CheckImageList();
      CheckLocalVisibility();
      CheckThreadPoolCancellation();
      CheckTreeModelReplacement();
      Console.WriteLine("PASS: image keys, orientation, transparency, resize, source lifetime, local visibility, cooperative cancellation, and rapid tree-model replacement with blocked background loads.");
      return 0;
    }
    catch (Exception exception)
    {
      Console.Error.WriteLine(exception);
      return 1;
    }
  }
}
