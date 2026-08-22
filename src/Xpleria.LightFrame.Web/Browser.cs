// -------------------------------------------------------------------------------
// <copyright file="Browser.cs" company="Xpleria.com">
//   Copyright (c) 2024 Neil Patrao. All rights reserved.
// </copyright>
// -------------------------------------------------------------------------------

namespace Xpleria.LightFrame.Web;

using System;
using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using System.Threading;
using System.Threading.Tasks;

/// <summary>
/// A static class used to launch a the browser with a specified URL.
/// </summary>
public static class Browser
{
    private static readonly HttpClient HttpClient = new();

    /// <summary>
    /// Begins waiting for the specified URL to become available and launches it in a browser
    /// without waiting for the operation to complete.
    /// </summary>
    /// <param name="url">The URL of the page to be launched.</param>
    /// <param name="cancellationToken">The token used to cancel the background wait before launching.</param>
    /// <param name="pageTitle">An optional title used to avoid launching a browser when a matching browser window is already open.</param>
    /// <remarks>
    /// This method returns immediately. Use <see cref="LaunchAsync(Uri, CancellationToken, string)"/>
    /// when the caller needs to await completion or observe cancellation and launch failures.
    /// </remarks>
    public static void Launch(Uri url, CancellationToken cancellationToken, string pageTitle = "")
    {
        _ = LaunchAsync(url, cancellationToken, pageTitle);
    }

    /// <summary>
    /// Waits asynchronously for the specified URL to become available and launches it in a browser.
    /// </summary>
    /// <param name="url">The URL of the page to be launched.</param>
    /// <param name="cancellationToken">The token used to cancel waiting before launching. It does not cancel a browser process after it has started.</param>
    /// <param name="pageTitle">An optional title used to avoid launching a browser when a matching browser window is already open.</param>
    /// <returns>A task that completes after the URL is available and browser startup has been requested, or immediately when a matching browser window already exists.</returns>
    /// <remarks>
    /// If <paramref name="url"/> is <see langword="null"/>, no operation is performed. If the operation is canceled,
    /// the returned task is canceled. Browser startup failures are reported by the returned task.
    /// </remarks>
    public static Task LaunchAsync(Uri url, CancellationToken cancellationToken, string pageTitle = "")
    {
        if (url is null)
        {
            return Task.CompletedTask;
        }

        return LaunchAsyncCore(url, pageTitle, cancellationToken);
    }

    /// <summary>
    /// Launches the page corresponding to the specified URL.
    /// </summary>
    /// <param name="url">The URL of the page to be launched.</param>
    /// <param name="pageTitle">The title of the page to check if it's already open (optional).</param>
    /// <param name="cancellationToken">The token used to cancel waiting or launching.</param>
    private static async Task LaunchAsyncCore(Uri url, string pageTitle, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        if (!string.IsNullOrEmpty(pageTitle))
        {
            var processes = Process.GetProcesses();

            if (CheckBrowserInstances(processes, "chrome", pageTitle) ||
                CheckBrowserInstances(processes, "firefox", pageTitle) ||
                CheckBrowserInstances(processes, "opera", pageTitle) ||
                CheckBrowserInstances(processes, "edge", pageTitle) ||
                CheckBrowserInstances(processes, "safari", pageTitle))
            {
                return;
            }
        }

        while (!await ServerIsRunning(url.ToString(), cancellationToken).ConfigureAwait(false))
        {
            await Task.Delay(500, cancellationToken).ConfigureAwait(false);
        }

        cancellationToken.ThrowIfCancellationRequested();

        if (RuntimeInformation.IsOSPlatform(OSPlatform.Windows))
        {
            try
            {
                LaunchBrowserOnWindows(url);
            }
            catch
            {
                Process.Start(new ProcessStartInfo(url.ToString()) { UseShellExecute = true });
                throw;
            }
        }
        else if (RuntimeInformation.IsOSPlatform(OSPlatform.Linux))
        {
            Process.Start("xdg-open", url.ToString());
        }
        else if (RuntimeInformation.IsOSPlatform(OSPlatform.OSX))
        {
            Process.Start("open", url.ToString());
        }
    }

    private static bool CheckBrowserInstances(Process[] processes, string browserName, string pageTitle)
    {
        foreach (var browserInstance in processes)
        {
            try
            {
                if (!browserInstance.ProcessName.Equals(browserName, StringComparison.InvariantCultureIgnoreCase))
                {
                    continue;
                }

                var title = browserInstance.MainWindowTitle;
                if (!string.IsNullOrEmpty(title) && title.StartsWith(pageTitle, StringComparison.InvariantCulture))
                {
                    return true;
                }
            }
            finally
            {
                browserInstance.Dispose();
            }

        }

        return false;
    }

    private static string GetDefaultBrowser()
    {
#if _WINDOWS
        const string userChoice = @"Software\Microsoft\Windows\Shell\Associations\UrlAssociations\http\UserChoice";

        using RegistryKey userChoiceKey = Registry.CurrentUser.OpenSubKey(userChoice);
        if (userChoiceKey == null)
        {
            return string.Empty;
        }

        object progIdValue = userChoiceKey.GetValue("Progid");
        if (progIdValue == null)
        {
            return string.Empty;
        }

        var progId = progIdValue.ToString();
        const string exeSuffix = ".exe";
        string path = progId + @"\shell\open\command";

        using RegistryKey pathKey = Registry.ClassesRoot.OpenSubKey(path);
        if (pathKey == null)
        {
            return string.Empty;
        }

        string raw = pathKey.GetValue(null)?.ToString();
        if (string.IsNullOrEmpty(raw))
        {
            return string.Empty;
        }

        raw = raw.ToUpperInvariant().Replace("\"", string.Empty, StringComparison.InvariantCulture);

        if (!raw.EndsWith(exeSuffix, StringComparison.InvariantCultureIgnoreCase))
        {
            int index = raw.LastIndexOf(exeSuffix, StringComparison.Ordinal);
            if (index > 0)
            {
                return raw.Substring(0, index + exeSuffix.Length);
            }

            return string.Empty;
        }

        return raw;
#else
        return string.Empty;
#endif
    }

    private static ProcessStartInfo GetBrowserProcessStartInfo(string fileName, string arguments)
    {
        return new ProcessStartInfo
        {
            CreateNoWindow = false,
            UseShellExecute = false,
            FileName = fileName,
            WindowStyle = ProcessWindowStyle.Normal,
            Arguments = arguments,
        };
    }

    private static void LaunchBrowserOnWindows(Uri url)
    {
        var chromeLocation = @"C:\Program Files (x86)\Google\Chrome\Application";
        var chromeExe = chromeLocation + "\\chrome.exe";

        if (File.Exists(chromeExe))
        {
            StartWebApp(url.ToString(), GetBrowserProcessStartInfo(chromeExe, "--app=" + url.ToString()));
            return;
        }

        var defaultBrowser = GetDefaultBrowser();

        if (!string.IsNullOrEmpty(defaultBrowser))
        {
            if (defaultBrowser.EndsWith("chrome.exe", StringComparison.InvariantCultureIgnoreCase))
            {
                StartWebApp(url.ToString(), GetBrowserProcessStartInfo(defaultBrowser, "--app=" + url.ToString()));
                return;
            }
            else if (defaultBrowser.EndsWith("firefox.exe", StringComparison.InvariantCultureIgnoreCase))
            {
                StartWebApp(url.ToString(), GetBrowserProcessStartInfo(defaultBrowser, "-new-window " + url.ToString()));
                return;
            }
            else
            {
                Process.Start(new ProcessStartInfo(url.ToString()) { UseShellExecute = true });
                return;
            }
        }

        Process.Start(new ProcessStartInfo(url.ToString()) { UseShellExecute = true });
    }

    private static void StartWebApp(string url, ProcessStartInfo startInfo)
    {
        try
        {
            using var process = Process.Start(startInfo);
        }
        catch
        {
            Process.Start(new ProcessStartInfo(url) { UseShellExecute = true });
            throw;
        }
    }

    private static async Task<bool> ServerIsRunning(string url, CancellationToken cancellationToken)
    {
        try
        {
            using var response = await HttpClient.GetAsync(url, cancellationToken).ConfigureAwait(false);
            return response.IsSuccessStatusCode;
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch
        {
            return false;
        }
    }
}
