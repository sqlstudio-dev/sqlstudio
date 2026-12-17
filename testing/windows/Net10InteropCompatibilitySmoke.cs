// Copyright (c) 2026 dev4fun. Licensed under GPL-2.0.
using System;
using System.ComponentModel;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using System.Runtime.Loader;
using System.Threading;
using System.Windows.Forms;
using System.Windows.Forms.Layout;

internal static class Net10InteropCompatibilitySmoke
{
  [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
  private static extern bool SetDllDirectory(string path);

  private static void Check(bool condition, string message)
  {
    if (!condition)
      throw new Exception(message);
  }

  internal static int Run(string binDirectory)
  {
    int failures = 0;
    Exception dispatchException = null;
    ThreadExceptionEventHandler onThreadException = (sender, args) => dispatchException = args.Exception;
    Action<string, Action> step = (name, action) =>
    {
      try
      {
        action();
        Console.WriteLine("PASS: " + name);
      }
      catch (Exception exception)
      {
        while (exception is TargetInvocationException && exception.InnerException != null)
          exception = exception.InnerException;
        failures++;
        Console.Error.WriteLine("FAIL: " + name + ": " + exception.GetType().Name + ": " + exception.Message);
      }
    };

    Check(OperatingSystem.IsWindows() && Environment.Version.Major == 10,
      "Interop regression requires Windows and the .NET 10 runtime.");
    Check(RuntimeInformation.ProcessArchitecture == Architecture.X64,
      "Interop regression requires an x64 process.");
    string bin = Path.GetFullPath(binDirectory);
    string assemblyPath = Path.Combine(bin, "mforms.wr.dll");
    Check(File.Exists(assemblyPath), "Build SqlStudio first: missing " + assemblyPath);
    if (!SetDllDirectory(bin))
      throw new Win32Exception(Marshal.GetLastWin32Error());

    Func<AssemblyLoadContext, AssemblyName, Assembly> resolve = (context, name) =>
    {
      string path = Path.Combine(bin, name.Name + ".dll");
      return File.Exists(path) ? context.LoadFromAssemblyPath(path) : null;
    };
    AssemblyLoadContext.Default.Resolving += resolve;
    Application.ThreadException += onThreadException;
    try
    {
      Console.WriteLine("Interop: " + RuntimeInformation.FrameworkDescription + ", x64, " + assemblyPath);
      Assembly assembly = AssemblyLoadContext.Default.LoadFromAssemblyPath(assemblyPath);
      Type layoutType = assembly.GetType("MySQL.Forms.FillLayout", throwOnError: true);
      foreach (string name in new[] { "ComputeLayout", "Layout", "GetPreferredSize" })
      {
        MethodInfo method = layoutType.GetMethod(name, BindingFlags.Public | BindingFlags.Instance | BindingFlags.DeclaredOnly);
        Check(method != null, "Missing FillLayout." + name);
        // JIT the actual C++/CLI method body. Merely loading or reflecting the
        // assembly does not catch invalid IL in a method that has not run yet.
        step("JIT FillLayout." + name, () => RuntimeHelpers.PrepareMethod(method.MethodHandle));
      }

      object engine = Activator.CreateInstance(layoutType, nonPublic: true);
      MethodInfo preferred = layoutType.GetMethod("GetPreferredSize");
      MethodInfo compute = layoutType.GetMethod("ComputeLayout");
      using (var plain = new Panel { Visible = false })
      {
        Size proposed = new Size(200, 150);
        step("empty FillLayout.GetPreferredSize", () =>
          Check((Size)preferred.Invoke(engine, new object[] { plain, proposed }) == proposed, "Empty preferred size"));
        step("empty FillLayout.ComputeLayout", () =>
          Check((Size)compute.Invoke(engine, new object[] { plain, proposed, false }) == proposed, "Empty measured size"));
        step("empty FillLayout.Layout", () => ((LayoutEngine)engine).Layout(plain, new LayoutEventArgs(plain, "Bounds")));
        using (var child = new Button { Size = new Size(80, 30) })
        {
          plain.Controls.Add(child);
          step("child FillLayout.GetPreferredSize", () => preferred.Invoke(engine, new object[] { plain, proposed }));
          step("child FillLayout.ComputeLayout", () => compute.Invoke(engine, new object[] { plain, proposed, false }));
          step("child FillLayout.Layout", () =>
          {
            ((LayoutEngine)engine).Layout(plain, new LayoutEventArgs(plain, "Bounds"));
            Check(child.Bounds == plain.DisplayRectangle, "Child fills the container before handle creation");
          });
        }
      }

      foreach (string name in new[] { "FillPanel", "FillGroupBox" })
        step(name + " hidden handle and asynchronous bounds", () =>
          CheckHiddenControl(assembly.GetType("MySQL.Forms." + name, throwOnError: true), () =>
          {
            if (dispatchException != null)
              throw new InvalidOperationException("Asynchronous layout failed.", dispatchException);
          }));

      Console.WriteLine(failures == 0 ? "PASS: C++/CLI fill-layout JIT and hidden control dispatch." :
        "FAIL: " + failures + " interop regression checks.");
      return failures == 0 ? 0 : 1;
    }
    finally
    {
      Application.ThreadException -= onThreadException;
      AssemblyLoadContext.Default.Resolving -= resolve;
      SetDllDirectory(null);
    }
  }

  private static void CheckHiddenControl(Type type, Action checkDispatch)
  {
    using (var control = (Control)Activator.CreateInstance(type))
    {
      // OnPaintBackground needs a native mforms backend. Never show these controls
      // or call paint APIs: hidden handles still exercise the real BeginInvoke path.
      control.Visible = false;
      LayoutEngine engine = control.LayoutEngine;
      control.Size = new Size(240, 160);
      Size proposed = new Size(200, 150);
      Check(control.GetPreferredSize(proposed) == proposed, "Empty preferred size");
      engine.Layout(control, new LayoutEventArgs(control, "Bounds"));
      using (var child = new Button { Size = new Size(80, 30), MinimumSize = new Size(40, 20) })
      {
        control.Controls.Add(child);
        control.GetPreferredSize(proposed);
        engine.Layout(control, new LayoutEventArgs(control, "Bounds"));
        Check(control.Handle != IntPtr.Zero, "Hidden control handle created");
        // A sentinel queued before Layout must be overwritten by the actual posted
        // ApplyContentBounds delegate before the final dispatch marker is observed.
        Rectangle sentinel = new Rectangle(9, 9, 40, 20);
        control.BeginInvoke((Action)(() => child.Bounds = sentinel));
        engine.Layout(control, new LayoutEventArgs(control, "Bounds"));
        bool dispatched = false;
        control.BeginInvoke((Action)(() => dispatched = true));
        var timeout = Stopwatch.StartNew();
        while (!dispatched && timeout.ElapsedMilliseconds < 5000)
        {
          Application.DoEvents();
          checkDispatch();
          Thread.Sleep(1);
        }
        checkDispatch();
        Check(dispatched, "BeginInvoke was dispatched on the UI thread");
        Check(child.Bounds != sentinel, "Queued layout changed the child bounds");
        Check(child.Bounds == control.DisplayRectangle, "Child fills the container after asynchronous layout");
      }
    }
  }
}
