using System;
using System.ComponentModel;
using System.Runtime.InteropServices;
using ApkShell.Tests;
using Microsoft.Win32;
using NUnit.Framework;

/// <summary>Points HKCU at a scratch key, so tests never touch the user's settings.</summary>
[SetUpFixture]
public class TestRunScope
{
    private const string ScratchRoot = @"Software\ApkShell.TestRuns";
    private static readonly IntPtr CurrentUser = new IntPtr(unchecked((int)0x80000001));

    private string scratchPath;

    [OneTimeSetUp]
    public void Redirect()
    {
        scratchPath = ScratchRoot + @"\" + Guid.NewGuid().ToString("N");
        using (RegistryKey scratch = Registry.CurrentUser.CreateSubKey(scratchPath))
        {
            Check(RegOverridePredefKey(CurrentUser, scratch.Handle.DangerousGetHandle()));
        }
    }

    [OneTimeTearDown]
    public void Restore()
    {
        MenuFixtures.DeleteDirectory();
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
