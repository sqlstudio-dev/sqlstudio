using System;
using System.ComponentModel;
using System.IO;
using System.Runtime.InteropServices;

namespace MySQLCA
{
  // hInstall is borrowed from Windows Installer. Only our temporary record handles are closed.
  internal sealed class MsiSession
  {
    private const uint ErrorMoreData = 234;
    private const uint InstallMessageInfo = 0x04000000;
    private const uint MaxCustomActionDataLength = 65536;
    private readonly uint handle;

    internal MsiSession(uint handle)
    {
      if (handle == 0)
        throw new ArgumentException("The Windows Installer session handle is invalid.");
      this.handle = handle;
    }

    internal unsafe string CustomActionData
    {
      get
      {
        uint length = 0;
        char empty = '\0';
        uint result = MsiNative.GetProperty(handle, "CustomActionData", &empty, ref length);
        if (result != 0 && result != ErrorMoreData)
          throw new Win32Exception((int)result, "Cannot read Windows Installer CustomActionData.");
        if (length == 0 || length > MaxCustomActionDataLength)
          throw new InvalidDataException("CustomActionData is empty or exceeds the size limit.");
        char[] buffer = new char[length + 1];
        uint capacity = (uint)buffer.Length;
        fixed (char* pointer = buffer)
        {
          result = MsiNative.GetProperty(handle, "CustomActionData", pointer, ref capacity);
          if (result != 0)
            throw new Win32Exception((int)result, "Cannot read Windows Installer CustomActionData.");
          return new string(pointer, 0, checked((int)capacity));
        }
      }
    }

    internal void Log(string message) { TryLog(handle, message); }

    internal static void TryLog(uint handle, string message)
    {
      if (handle == 0)
        return;
      uint record = 0;
      try
      {
        record = MsiNative.CreateRecord(1);
        if (record == 0)
          return;
        // Use a constant record format and put the message in its data field.
        if (MsiNative.SetRecordString(record, 0, "[1]") == 0 &&
          MsiNative.SetRecordString(record, 1, message) == 0)
          MsiNative.ProcessMessage(handle, InstallMessageInfo, record);
      }
      catch (Exception)
      {
        // Logging is best effort, including when a caller supplied an invalid session handle.
      }
      finally
      {
        if (record != 0)
        {
          try { MsiNative.CloseHandle(record); }
          catch (Exception) { }
        }
      }
    }
  }

  internal static partial class MsiNative
  {
    [LibraryImport("kernel32.dll", EntryPoint = "GetModuleHandleExW", SetLastError = true)]
    internal static partial int GetModuleHandleEx(uint flags, nint address, out nint module);

    [LibraryImport("msi.dll", EntryPoint = "MsiGetPropertyW", StringMarshalling = StringMarshalling.Utf16)]
    internal static unsafe partial uint GetProperty(uint handle, string name, char* buffer, ref uint length);

    [LibraryImport("msi.dll", EntryPoint = "MsiCreateRecord")]
    internal static partial uint CreateRecord(uint fields);

    [LibraryImport("msi.dll", EntryPoint = "MsiRecordSetStringW", StringMarshalling = StringMarshalling.Utf16)]
    internal static partial uint SetRecordString(uint record, uint field, string value);

    [LibraryImport("msi.dll", EntryPoint = "MsiProcessMessage")]
    internal static partial int ProcessMessage(uint handle, uint messageType, uint record);

    [LibraryImport("msi.dll", EntryPoint = "MsiCloseHandle")]
    internal static partial uint CloseHandle(uint handle);
  }
}
