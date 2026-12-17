using System;
using System.IO;
using System.Linq;
using System.Threading;
using System.Diagnostics;
using System.Runtime.InteropServices;
using MySQL.SqlStudio;
using MySQL.Utilities;
using ComDataObject = System.Runtime.InteropServices.ComTypes.IDataObject;
using FormsDataObject = System.Windows.Forms.DataObject;

internal static class Program
{
  [STAThread]
  private static int Main(string[] args)
  {
    try
    {
      if (args.Length != 0 && args[0] == "--secondary")
        return ApplicationInstanceManager.CreateSingleInstance(args[1], args.Skip(2).ToArray(), (_, _) => { }) ? 2 : 0;
      ProtocolRejectsMalformedFrames();
      DragDataRoundTripsWithoutSerialization();
      InstanceForwardingIsPerRequest();
      Console.WriteLine("PASS: bounded IPC, cross-process arguments, managed and COM drag data.");
      return 0;
    }
    catch (Exception exception) { Console.Error.WriteLine(exception); return 1; }
  }
  private static void Assert(bool condition, string message)
  {
    if (!condition) throw new Exception(message);
  }
  private static void ProtocolRejectsMalformedFrames()
  {
    string[] args = { "", "Za\u017c\u00f3\u0142\u0107 \U0001f600", @"C:\folder with spaces\file.mwb", "--query=select 1" };
    byte[] bytes = InstanceProxy.EncodeArguments(args);
    var actual = InstanceProxy.ReadArgumentsAsync(new MemoryStream(bytes), CancellationToken.None).GetAwaiter().GetResult();
    Assert(actual.SequenceEqual(args), "IPC arguments did not round-trip.");
    foreach (byte[] malformed in new[] {
      BitConverter.GetBytes(int.MaxValue), BitConverter.GetBytes(-1), bytes.Take(bytes.Length - 1).ToArray(),
      bytes.Select((b, i) => i == 4 ? (byte)99 : b).ToArray(),
      bytes.Select((b, i) => i >= 8 && i < 12 ? (byte)255 : b).ToArray(),
      bytes.Select((b, i) => i >= 12 && i < 16 ? (byte)255 : b).ToArray() })
    {
      bool rejected = false;
      try { InstanceProxy.ReadArgumentsAsync(new MemoryStream(malformed), CancellationToken.None).GetAwaiter().GetResult(); }
      catch (Exception exception) when (exception is IOException || exception is InvalidDataException) { rejected = true; }
      Assert(rejected, "Malformed IPC message was accepted.");
    }
  }
  private static void DragDataRoundTripsWithoutSerialization()
  {
    using var native = new MySQL.Utilities.DataObject();
    var data = new FormsDataObject(native);
    ComDataObject com = data;
    var pointer = new IntPtr(0x1234);
    var wrapper = new object();
    const string text = "Za\u017c\u00f3\u0142\u0107 \U0001f600";
    com.SetDataEx("com.mysql.studio.drag-source", pointer);
    com.SetDataEx("sqlstudio.test-object", wrapper);
    com.SetDataEx(System.Windows.Forms.DataFormats.UnicodeText, text);
    Assert(Equals(data.GetData("com.mysql.studio.drag-source", false), pointer), "Native pointer was lost.");
    Assert(ReferenceEquals(data.GetData("sqlstudio.test-object", false), wrapper), "Managed wrapper was copied or lost.");
    Assert((string)data.GetData(System.Windows.Forms.DataFormats.UnicodeText) == text, "Drag text was lost.");
    Assert(data.GetFormats().Contains("sqlstudio.test-object"), "Object format missing.");
    Assert(data.TryGetData<object>("sqlstudio.test-object", out var typed) && ReferenceEquals(typed, wrapper), "Typed object retrieval failed.");
    Assert(!data.TryGetData<string>("sqlstudio.test-object", out _), "Typed retrieval accepted the wrong type.");
    ((ComDataObject)native).SetManagedData("sqlstudio.codec.string", text);
    Assert((string)((ComDataObject)native).GetManagedData("sqlstudio.codec.string") == text, "COM string codec failed.");
    byte[] bytes = { 0, 1, 255 };
    ((ComDataObject)native).SetManagedData("sqlstudio.codec.bytes", bytes);
    Assert(((byte[])((ComDataObject)native).GetManagedData("sqlstudio.codec.bytes")).SequenceEqual(bytes), "COM bytes codec failed.");
    ((ComDataObject)native).SetManagedData("sqlstudio.codec.object", wrapper);
    Assert(ReferenceEquals(((ComDataObject)native).GetManagedData("sqlstudio.codec.object"), wrapper), "COM reference failed.");
    var external = new FormsDataObject();
    external.SetData("sqlstudio.bad", new MemoryStream(new byte[24]));
    Assert(((ComDataObject)external).GetManagedData("sqlstudio.bad") == null, "Foreign data accepted.");
    foreach (byte kind in new byte[] { 1, 2, 99 })
    {
      byte[] malformed = new byte[21];
      new Guid("2D675D88-7E3D-45C0-9DA9-058BF37C614A").ToByteArray().CopyTo(malformed, 0);
      malformed[16] = kind;
      BitConverter.GetBytes(int.MaxValue).CopyTo(malformed, 17);
      external.SetData("sqlstudio.bad", new MemoryStream(malformed));
      Assert(((ComDataObject)external).GetManagedData("sqlstudio.bad") == null, "Malformed drag data accepted.");
    }
    Assert(((ComDataObject)native).GetManagedData("sqlstudio.missing") == null, "Missing drag data was accepted.");
    IntPtr unknown = Marshal.GetIUnknownForObject(data);
    try
    {
      var roundTrip = new FormsDataObject(Marshal.GetObjectForIUnknown(unknown));
      Assert(ReferenceEquals(roundTrip.GetData("sqlstudio.test-object", false), wrapper), "OLE wrapper identity failed.");
    }
    finally { Marshal.Release(unknown); }
  }
  private static void InstanceForwardingIsPerRequest()
  {
    string name = "SqlStudio.RuntimeTest." + Guid.NewGuid().ToString("N");
    using var received = new AutoResetEvent(false);
    string[] actual = null;
    bool first = ApplicationInstanceManager.CreateSingleInstance(name, Array.Empty<string>(), (_, e) =>
    {
      Assert(!e.IsFirstInstance, "Subsequent launch reported first instance.");
      actual = e.CommandLineArgs;
      received.Set();
    });
    Assert(first, "First launch was not registered.");
    foreach (string value in new[] { "Za\u017c\u00f3\u0142\u0107 \U0001f600", "second launch", "" })
    {
      var start = new ProcessStartInfo(Environment.ProcessPath) { UseShellExecute = false, CreateNoWindow = true };
      start.ArgumentList.Add("--secondary"); start.ArgumentList.Add(name); start.ArgumentList.Add(value);
      start.ArgumentList.Add(@"C:\folder with spaces\file.mwb");
      using var child = Process.Start(start);
      if (!child.WaitForExit(15000)) { child.Kill(true); throw new Exception("Secondary launch timed out."); }
      Assert(child.ExitCode == 0, "Secondary launch became another primary or failed.");
      Assert(received.WaitOne(5000), "Arguments were not delivered.");
      Assert(actual.SequenceEqual(new[] { value, @"C:\folder with spaces\file.mwb" }), "Forwarded arguments changed.");
    }
  }
}
namespace MySQL.SqlStudio
{
  internal static class Logger
  {
    public static void LogError(string source, string message) => Console.Error.WriteLine(source + ": " + message);
  }
}
