/*
 * Copyright (c) 2026 dev4fun. All rights reserved.
 * Copyright (c) 2010, 2019, Oracle and/or its affiliates. All rights reserved.

 *
 * This program is free software; you can redistribute it and/or modify
 * it under the terms of the GNU General Public License, version 2.0,
 * as published by the Free Software Foundation.
 *
 * This program is designed to work with certain software (including
 * but not limited to OpenSSL) that is licensed under separate terms, as
 * designated in a particular file or component or in included license
 * documentation.  The authors of MySQL hereby grant you an additional
 * permission to link the program and your derivative works with the
 * separately licensed software that they have either included with
 * the program or referenced in the documentation.
 * This program is distributed in the hope that it will be useful,  but
 * WITHOUT ANY WARRANTY; without even the implied warranty of
 * MERCHANTABILITY or FITNESS FOR A PARTICULAR PURPOSE.  See
 * the GNU General Public License, version 2.0, for more details.
 *
 * You should have received a copy of the GNU General Public License
 * along with this program; if not, write to the Free Software Foundation, Inc.,
 * 51 Franklin St, Fifth Floor, Boston, MA 02110-1301 USA 
 */

using System;
using System.Diagnostics;
using System.IO;
using System.IO.Pipes;
using System.Security.Cryptography;
using System.Security.Principal;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace MySQL.SqlStudio
{
  /// <summary>Forwards subsequent launches to the application in this user's Windows session.</summary>
  public static class ApplicationInstanceManager
  {
    private static Mutex instanceMutex;
    private static readonly CancellationTokenSource shutdown = new CancellationTokenSource();
    private const int ConnectionTimeoutMilliseconds = 5000;

    public static bool CreateSingleInstance(string name, string[] args,
      EventHandler<InstanceCallbackEventArgs> callback)
    {
      ArgumentNullException.ThrowIfNull(name);
      ArgumentNullException.ThrowIfNull(args);
      ArgumentNullException.ThrowIfNull(callback);

      // Local scopes the lifetime marker to this terminal session. The SID also distinguishes
      // accounts with identical display names; pipe names include the session explicitly.
      string identity = name + "|" + WindowsIdentity.GetCurrent().User.Value + "|" +
        Process.GetCurrentProcess().SessionId;
      string suffix;
      using (SHA256 hash = SHA256.Create())
        suffix = Convert.ToHexString(hash.ComputeHash(Encoding.UTF8.GetBytes(identity)));
      string pipeName = "SqlStudio-" + suffix;
      bool firstInstance;
      Mutex marker = new Mutex(false, @"Local\" + pipeName, out firstInstance);
      if (firstInstance)
      {
        instanceMutex = marker; // Keeping the handle alive reserves this instance until process exit.
        try
        {
          NamedPipeServerStream server = CreateServer(pipeName);
          AppDomain.CurrentDomain.ProcessExit += delegate
          {
            shutdown.Cancel();
            instanceMutex.Dispose();
          };
          _ = ListenAsync(pipeName, server, callback);
          return true;
        }
        catch
        {
          instanceMutex.Dispose();
          instanceMutex = null;
          throw;
        }
      }

      using (marker)
      {
        try
        {
          using (NamedPipeClientStream client = new NamedPipeClientStream(".", pipeName,
            PipeDirection.InOut, PipeOptions.Asynchronous | PipeOptions.CurrentUserOnly))
          using (CancellationTokenSource timeout = new CancellationTokenSource(ConnectionTimeoutMilliseconds))
          {
            client.ConnectAsync(timeout.Token).GetAwaiter().GetResult();
            byte[] message = InstanceProxy.EncodeArguments(args);
            client.WriteAsync(message, 0, message.Length, timeout.Token).GetAwaiter().GetResult();
            byte[] acknowledgement = new byte[1];
            if (client.ReadAsync(acknowledgement, 0, 1, timeout.Token).GetAwaiter().GetResult() != 1 ||
              acknowledgement[0] != 1)
              throw new IOException("The running instance did not acknowledge the command line.");
          }
        }
        catch (Exception exception)
        {
          Logger.LogError("SqlStudio", "Sending command line parameters to existing instance failed: " +
            exception.Message + "\n");
          MessageBox.Show("SqlStudio could not pass command line parameters to the running instance. " +
            "Close the existing SqlStudio process and try again.", "SqlStudio Execution Problem",
            MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
      }
      return false;
    }

    private static NamedPipeServerStream CreateServer(string name)
    {
      return new NamedPipeServerStream(name, PipeDirection.InOut, 1, PipeTransmissionMode.Byte,
        PipeOptions.Asynchronous | PipeOptions.CurrentUserOnly);
    }

    private static async Task ListenAsync(string name, NamedPipeServerStream server,
      EventHandler<InstanceCallbackEventArgs> callback)
    {
      while (!shutdown.IsCancellationRequested)
      {
        using (server)
        {
          try
          {
            await server.WaitForConnectionAsync(shutdown.Token).ConfigureAwait(false);
            using (CancellationTokenSource timeout = CancellationTokenSource.CreateLinkedTokenSource(shutdown.Token))
            {
              timeout.CancelAfter(ConnectionTimeoutMilliseconds);
              string[] args = await InstanceProxy.ReadArgumentsAsync(server, timeout.Token).ConfigureAwait(false);
              await server.WriteAsync(new byte[] { 1 }, 0, 1, timeout.Token).ConfigureAwait(false);
              // Each request owns its arguments, avoiding races between successive launches.
              callback(null, new InstanceCallbackEventArgs(false, args));
            }
          }
          catch (Exception exception) when (exception is IOException || exception is OperationCanceledException ||
            exception is ArgumentException || exception is InvalidDataException)
          {
            if (!shutdown.IsCancellationRequested)
              Logger.LogError("SqlStudio", "Single-instance communication failed: " + exception.Message + "\n");
          }
          catch (Exception exception)
          {
            Logger.LogError("SqlStudio", "Single-instance callback failed: " + exception.Message + "\n");
          }
        }
        if (shutdown.IsCancellationRequested)
          break;
        try
        {
          server = CreateServer(name);
        }
        catch (Exception exception)
        {
          Logger.LogError("SqlStudio", "Cannot restart single-instance communication: " + exception.Message + "\n");
          break;
        }
      }
    }
  }
}
