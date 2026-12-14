using System;
using System.IO;
using System.Linq;
using WixToolset.Dtf.WindowsInstaller;

internal static class Program
{
    // Native smoke-test host: never place credentials on a command line or in output.
    [STAThread]
    private static int Main(string[] args)
    {
        if (args.Length != 1 || !File.Exists(Path.Combine(args[0], ".env.local"))) return 87;
        string root = args[0];
        string key = File.ReadLines(Path.Combine(root, ".env.local")).First(l => l.StartsWith("OPENAI_API_KEY=")).Split(new[] { '=' }, 2)[1].Trim().Trim('\"', '\'');
        if (string.IsNullOrWhiteSpace(key)) return 87;
        int result = 0;
        string log = Path.Combine(root, "artifacts", "installer-smoke.log");
        Installer.SetInternalUI(InstallUIOptions.Full);
        Installer.EnableLog(InstallLogModes.Verbose, log);
        try { Installer.InstallProduct(Path.Combine(root, "artifacts", "installers", "Pali-Windows-x64.msi"), "OPENAI_API_KEY=\"" + key + "\" REBOOT=ReallySuppress"); }
        catch (InstallerException error) { result = error.ErrorCode; }
        catch { result = 1; }
        finally
        {
            Installer.EnableLog(InstallLogModes.None, null);
            if (File.Exists(log)) File.WriteAllText(log, File.ReadAllText(log).Replace(key, "[redacted]"));
            File.WriteAllText(Path.Combine(root, "artifacts", "installer-smoke-result.txt"), result.ToString());
        }
        return result;
    }
}
