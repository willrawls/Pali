using System;
using System.IO;
using System.Net;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Security.Cryptography;
using System.Text;
using System.Diagnostics;
using WixToolset.Dtf.WindowsInstaller;

public static class Actions
{
    [CustomAction]
    public static ActionResult OpenHelp(Session session)
    {
        try { Process.Start(new ProcessStartInfo("https://alreadyhere.training/walk-the-path/#setup") { UseShellExecute = true }); } catch { }
        return ActionResult.Success;
    }
    [CustomAction]
    public static ActionResult ValidateKey(Session session)
    {
        session["PALI_VALIDATION_ERROR"] = "An OpenAI API key must be successfully validated before installation can continue.";
        session["PALI_VALIDATED"] = "";
        session["PALI_SEALED_KEY"] = "";
        var key = session["OPENAI_API_KEY"].Trim();
        if (!key.StartsWith("sk-", StringComparison.Ordinal) || key.Length < 20 || key.IndexOfAny(new[] { ' ', '\r', '\n', '\t' }) >= 0)
            return Reject(session, "Enter your complete OpenAI project API key to continue installation.");
        try
        {
            ServicePointManager.SecurityProtocol = SecurityProtocolType.Tls12;
            using (var http = new HttpClient { Timeout = TimeSpan.FromSeconds(25) })
            using (var request = new HttpRequestMessage(HttpMethod.Get, "https://api.openai.com/v1/models"))
            {
                request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", key);
                using (var response = http.SendAsync(request).GetAwaiter().GetResult())
                {
                    if (!response.IsSuccessStatusCode)
                        return Reject(session, "OpenAI could not validate this key (HTTP " + (int)response.StatusCode + "). Check the key, its Models read permission, and your connection. Installation has not continued.");
                }
            }
            session["PALI_SEALED_KEY"] = Convert.ToBase64String(ProtectedData.Protect(Encoding.UTF8.GetBytes(key), Encoding.UTF8.GetBytes("Pali.OpenAI.v1"), DataProtectionScope.CurrentUser));
            session["PALI_VALIDATED"] = "1";
            return ActionResult.Success;
        }
        catch { return Reject(session, "Could not reach OpenAI to validate the key. Check your connection and try again. Installation requires a valid key and internet access."); }
    }
    private static ActionResult Reject(Session session, string message)
    {
        // Never log a request, response body, property value or credential.
        session["PALI_VALIDATION_ERROR"] = message;
        return ActionResult.Success;
    }
    [CustomAction]
    public static ActionResult LaunchPali(Session session)
    {
        try
        {
            var folder = session["INSTALLFOLDER"];
            var executable = Path.Combine(folder, "Pali.Desktop.exe");
            if (!File.Exists(executable)) return ActionResult.Failure;
            Process.Start(new ProcessStartInfo(executable) { WorkingDirectory = folder, UseShellExecute = true });
            return ActionResult.Success;
        }
        catch { return ActionResult.Failure; }
    }
    [CustomAction]
    public static ActionResult SaveSealedKey(Session session)
    {
        try
        {
            var path = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Pali");
            Directory.CreateDirectory(path);
            File.WriteAllBytes(Path.Combine(path, "openai-key.pending"), Convert.FromBase64String(session.CustomActionData["Key"]));
            return ActionResult.Success;
        }
        catch { return ActionResult.Failure; }
    }
    [CustomAction]
    public static ActionResult RollbackKey(Session session)
    {
        try { File.Delete(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Pali", "openai-key.pending")); } catch { }
        return ActionResult.Success;
    }
    [CustomAction]
    public static ActionResult CommitKey(Session session)
    {
        try
        {
            var folder = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Pali");
            var pending = Path.Combine(folder, "openai-key.pending");
            var target = Path.Combine(folder, "openai-key.bin");
            if (File.Exists(target)) File.Replace(pending, target, null);
            else File.Move(pending, target);
            return ActionResult.Success;
        }
        catch { return ActionResult.Failure; }
    }

}
