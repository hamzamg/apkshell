using System;
using System.ComponentModel;
using System.IO;
using System.Reflection;
using System.Runtime.InteropServices;
using ApkShell;
using ApkShell.Tests;
using Microsoft.Win32;
using NUnit.Framework;

/// <summary>Gives the tests their own HKCU and error log; the real ones stay as they are.</summary>
[SetUpFixture]
public class TestRunScope
{
    private const string ScratchRoot = @"Software\ApkShell.TestRuns";
    private static readonly IntPtr CurrentUser = new IntPtr(unchecked((int)0x80000001));

    private string scratchPath;
    private string logFolder;

    [OneTimeSetUp]
    public void Redirect()
    {
        scratchPath = ScratchRoot + @"\" + Guid.NewGuid().ToString("N");
        using (RegistryKey scratch = Registry.CurrentUser.CreateSubKey(scratchPath))
        {
            Check(RegOverridePredefKey(CurrentUser, scratch.Handle.DangerousGetHandle()));
        }
        logFolder = Path.Combine(Path.GetTempPath(), "ApkShell.TestLogs-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(logFolder);
        SetLogFile("_logPath", "apkshellext-error.log");
        SetLogFile("_rotatedPath", "apkshellext-error.1.log");
    }

    private void SetLogFile(string field, string name)
    {
        typeof(AppPackageReader).Assembly.GetType("ApkShell.Diagnostics.ErrorLog", true)
            .GetField(field, BindingFlags.Static | BindingFlags.NonPublic).SetValue(null, Path.Combine(logFolder, name));
    }

    [OneTimeTearDown]
    public void Restore()
    {
        MenuFixtures.DeleteDirectory();
        Directory.Delete(logFolder, true);
        Check(RegOverridePredefKey(CurrentUser, IntPtr.Zero));
        Registry.CurrentUser.DeleteSubKeyTree(scratchPath, false);
        using (RegistryKey root = Registry.CurrentUser.OpenSubKey(ScratchRoot))
        {
            if (root != null && root.SubKeyCount > 0) return;
        }
        Registry.CurrentUser.DeleteSubKey(ScratchRoot, false);
    }

    private static void Check(int result)
    {
        if (result != 0) throw new Win32Exception(result);
    }

    [DllImport("advapi32.dll")]
    private static extern int RegOverridePredefKey(IntPtr key, IntPtr replacement);
}
