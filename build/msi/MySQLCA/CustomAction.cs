/* Copyright (c) 2011, 2013 Oracle and/or its affiliates. All rights reserved.
 * Copyright (c) 2026 dev4fun. All rights reserved.

 This program is free software; you can redistribute it and/or modify
 it under the terms of the GNU General Public License as published by
 the Free Software Foundation; version 2 of the License.

 This program is distributed in the hope that it will be useful,
 but WITHOUT ANY WARRANTY; without even the implied warranty of
 MERCHANTABILITY or FITNESS FOR A PARTICULAR PURPOSE.  See the
 GNU General Public License for more details.

 You should have received a copy of the GNU General Public License
 along with this program; if not, write to the Free Software
 Foundation, Inc., 51 Franklin St, Fifth Floor, Boston, MA 02110-1301  USA */

using System;
using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;

namespace MySQLCA
{
  // Windows Installer loads these exports directly. There is no CLR/DTF hosting layer.
  public static unsafe class CustomActions
  {
    private const uint Success = 0;
    private const uint Failure = 1603;
    private const int PythonTimeoutMilliseconds = 5 * 60 * 1000;

    [UnmanagedCallersOnly(EntryPoint = "PrecompilePythonFiles", CallConvs = new[] { typeof(CallConvStdcall) })]
    public static uint PrecompilePythonFiles(uint hInstall)
    {
      return Execute(hInstall, nameof(PrecompilePythonFiles),
        (nint)(delegate* unmanaged[Stdcall]<uint, uint>)&PrecompilePythonFiles, session =>
        {
          string installPath = ValidateDirectory(session.CustomActionData);
          string pythonDirectory = ValidateDirectory(Path.Combine(installPath, "python"));
          string executable = Path.Combine(installPath, "python.exe");
          RejectReparsePoints(executable);
          ProcessStartInfo start = new ProcessStartInfo(executable)
          {
            UseShellExecute = false,
            CreateNoWindow = true,
            WindowStyle = ProcessWindowStyle.Hidden,
            WorkingDirectory = pythonDirectory
          };
          start.Environment["PYTHONHOME"] = pythonDirectory;
          start.Environment.Remove("PYTHONPATH");
          start.Environment.Remove("PYTHONPYCACHEPREFIX");
          start.ArgumentList.Add("-mcompileall");
          start.ArgumentList.Add("..");
          using Process process = Process.Start(start) ?? throw new IOException("Python could not be started.");
          if (!process.WaitForExit(PythonTimeoutMilliseconds))
          {
            process.Kill(entireProcessTree: true);
            process.WaitForExit();
            throw new TimeoutException("Python bytecode compilation timed out.");
          }
          if (process.ExitCode != 0)
            throw new IOException("Python bytecode compilation failed with exit code " + process.ExitCode + ".");
        });
    }

    [UnmanagedCallersOnly(EntryPoint = "DeleteFolders", CallConvs = new[] { typeof(CallConvStdcall) })]
    public static uint DeleteFolders(uint hInstall)
    {
      return Execute(hInstall, nameof(DeleteFolders),
        (nint)(delegate* unmanaged[Stdcall]<uint, uint>)&DeleteFolders, session =>
        {
          string target = ValidateDirectory(session.CustomActionData);
          if (!Directory.Exists(target))
            return;
          string? parent = Directory.GetParent(target)?.FullName;
          session.Log("Deleting: " + target);
          DeleteDirectoryTree(target);
          session.Log("Deleted: " + target);
          if (parent != null && !IsRoot(parent) && Directory.Exists(parent))
          {
            RejectReparsePoints(parent);
            session.Log("Checking for empty parent: " + parent);
            using var entries = Directory.EnumerateFileSystemEntries(parent).GetEnumerator();
            if (!entries.MoveNext())
            {
              entries.Dispose();
              Directory.Delete(parent, false);
              session.Log("Deleted: " + parent);
            }
          }
        });
    }

    [UnmanagedCallersOnly(EntryPoint = "DeleteFilesWildcard", CallConvs = new[] { typeof(CallConvStdcall) })]
    public static uint DeleteFilesWildcard(uint hInstall)
    {
      return Execute(hInstall, nameof(DeleteFilesWildcard),
        (nint)(delegate* unmanaged[Stdcall]<uint, uint>)&DeleteFilesWildcard, session =>
        {
          // The delimiter belongs to the suffix: installation paths may contain commas.
          string arguments = session.CustomActionData;
          int delimiter = arguments.LastIndexOf(',');
          if (delimiter <= 0 || delimiter == arguments.Length - 1)
            throw new ArgumentException("Expected an absolute directory followed by a comma and file pattern.");
          string target = ValidateDirectory(arguments.Substring(0, delimiter));
          string pattern = arguments.Substring(delimiter + 1);
          if (pattern == "." || pattern == ".." || pattern.IndexOfAny(new[] { '\\', '/', ':' }) >= 0)
            throw new ArgumentException("The file pattern must not contain a path.");
          if (!Directory.Exists(target))
            return;
          foreach (string file in Directory.EnumerateFiles(target, pattern, SearchOption.TopDirectoryOnly))
          {
            // File.Delete removes a file symlink itself, never its target.
            session.Log("Deleting: " + file);
            File.Delete(file);
          }
        });
    }

    [UnmanagedCallersOnly(EntryPoint = "DeletePycacheFolders", CallConvs = new[] { typeof(CallConvStdcall) })]
    public static uint DeletePycacheFolders(uint hInstall)
    {
      return Execute(hInstall, nameof(DeletePycacheFolders),
        (nint)(delegate* unmanaged[Stdcall]<uint, uint>)&DeletePycacheFolders, session =>
        {
          string target = ValidateDirectory(session.CustomActionData);
          if (Directory.Exists(target))
            DeletePycacheDirectories(target, session);
        });
    }

    private static uint Execute(uint hInstall, string name, nint exportAddress, Action<MsiSession> action)
    {
      try
      {
        // NativeAOT does not support unloading its runtime. Pin our actual loaded image before
        // running an action, even when MSI later calls FreeLibrary on its temporary DLL path.
        if (MsiNative.GetModuleHandleEx(0x00000005, exportAddress, out _) == 0) // PIN | FROM_ADDRESS
          throw new Win32Exception(Marshal.GetLastWin32Error(), "Cannot pin the native custom-action module.");
        MsiSession session = new MsiSession(hInstall);
        session.Log("Entering CustomAction: " + name);
        action(session);
        session.Log("Exiting CustomAction: " + name);
        return Success;
      }
      catch (Exception exception)
      {
        // Exceptions must never propagate across the unmanaged MSI entry-point boundary.
        MsiSession.TryLog(hInstall, "Exception in CustomAction " + name + ": " + exception.Message);
        return Failure;
      }
    }

    private static string ValidateDirectory(string value)
    {
      if (string.IsNullOrWhiteSpace(value) || !Path.IsPathFullyQualified(value))
        throw new ArgumentException("An absolute directory path is required.");
      string path = Path.TrimEndingDirectorySeparator(Path.GetFullPath(value));
      if (IsRoot(path))
        throw new ArgumentException("A filesystem root cannot be used by a cleanup action.");
      RejectReparsePoints(path);
      if (File.Exists(path) && !Directory.Exists(path))
        throw new ArgumentException("The cleanup target is not a directory.");
      return path;
    }

    private static bool IsRoot(string path)
    {
      return string.Equals(Path.TrimEndingDirectorySeparator(path),
        Path.TrimEndingDirectorySeparator(Path.GetPathRoot(path) ?? string.Empty), StringComparison.OrdinalIgnoreCase);
    }

    private static void RejectReparsePoints(string path)
    {
      string? current = path;
      while (current != null)
      {
        try
        {
          if ((File.GetAttributes(current) & FileAttributes.ReparsePoint) != 0)
            throw new IOException("A custom action cannot follow a reparse point: " + current);
        }
        catch (FileNotFoundException) { }
        catch (DirectoryNotFoundException) { }
        current = Path.GetDirectoryName(current);
      }
    }

    private static void DeleteDirectoryTree(string path)
    {
      RejectReparsePoints(path);
      foreach (FileSystemInfo entry in new DirectoryInfo(path).EnumerateFileSystemInfos())
      {
        FileAttributes attributes = entry.Attributes;
        if ((attributes & FileAttributes.ReparsePoint) != 0)
        {
          // Remove only the link. Never enumerate its destination.
          if ((attributes & FileAttributes.Directory) != 0)
            Directory.Delete(entry.FullName, false);
          else
            File.Delete(entry.FullName);
        }
        else if ((attributes & FileAttributes.Directory) != 0)
          DeleteDirectoryTree(entry.FullName);
        else
          File.Delete(entry.FullName);
      }
      Directory.Delete(path, false);
    }

    private static void DeletePycacheDirectories(string path, MsiSession session)
    {
      RejectReparsePoints(path);
      foreach (DirectoryInfo child in new DirectoryInfo(path).EnumerateDirectories())
      {
        if ((child.Attributes & FileAttributes.ReparsePoint) != 0)
        {
          session.Log("Skipping reparse point: " + child.FullName);
          continue;
        }
        if (string.Equals(child.Name, "__pycache__", StringComparison.OrdinalIgnoreCase))
        {
          session.Log("Deleting: " + child.FullName);
          DeleteDirectoryTree(child.FullName);
        }
        else
          DeletePycacheDirectories(child.FullName, session);
      }
    }
  }
}
