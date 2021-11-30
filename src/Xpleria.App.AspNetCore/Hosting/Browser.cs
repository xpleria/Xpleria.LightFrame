// -------------------------------------------------------------------------------
// <copyright file="Browser.cs" company="Xpleria.com">
//   Copyright (c) 2021 Xpleria.com. All rights reserved.
// </copyright>
// -------------------------------------------------------------------------------
namespace Xpleria.App.AspNetCore.Hosting
{
    using System;
    using System.Diagnostics;
    using System.IO;
    using System.Net;
    using System.Runtime.InteropServices;
    using System.Threading;
    using System.Threading.Tasks;

    /// <summary>
    /// A static class used to launch a the browser with a specified URL.
    /// </summary>
    public static class Browser
    {
        /// <summary>
        /// Launches the page corresponding to the specified URL.
        /// </summary>
        /// <param name="url">The URL of the page to be launched.</param>
        /// <param name="cancellationToken">The cancellation token of the application that signals when closing.</param>
        /// <param name="pageTitle">The title of the page to check if it's already open (optional).</param>
        public static void Launch(Uri url, CancellationToken cancellationToken, string pageTitle = "")
        {
            if (url is null)
            {
                return;
            }

            Task.Run(async () =>
            {
                using var manualResetEvent = new ManualResetEvent(false);
                cancellationToken.Register(() =>
                {
                    if (!manualResetEvent.SafeWaitHandle.IsClosed && !manualResetEvent.SafeWaitHandle.IsInvalid)
                    {
                        manualResetEvent.Set();
                    }
                });

                while (!await ServerIsRunning(url.ToString()))
                {
                    manualResetEvent.WaitOne(500);
                }

                Launch(url, pageTitle);
            });
        }

        /// <summary>
        /// Launches the page corresponding to the specified URL.
        /// </summary>
        /// <param name="url">The URL of the page to be launched.</param>
        /// <param name="pageTitle">The title of the page to check if it's already open (optional).</param>
        private static void Launch(Uri url, string pageTitle = "")
        {
            if (!string.IsNullOrEmpty(pageTitle))
            {
                if (CheckBrowserInstances(Process.GetProcessesByName("chrome"), pageTitle) || CheckBrowserInstances(Process.GetProcessesByName("firefox"), pageTitle) ||
                    CheckBrowserInstances(Process.GetProcessesByName("opera"), pageTitle) || CheckBrowserInstances(Process.GetProcessesByName("edge"), pageTitle) ||
                    CheckBrowserInstances(Process.GetProcessesByName("safari"), pageTitle))
                {
                    return;
                }
            }

            if (url is null)
            {
                throw new ArgumentNullException(nameof(url));
            }

            if (RuntimeInformation.IsOSPlatform(OSPlatform.Windows))
            {
                Task.Run(() =>
                {
                    try
                    {
                        LaunchBrowserOnWindows(url);
                    }
                    catch (Exception)
                    {
                        Process.Start(new ProcessStartInfo(url.ToString()) { UseShellExecute = true });
                        throw;
                    }
                });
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

        private static bool CheckBrowserInstances(Process[] browserInstances, string pageTitle)
        {
            foreach (var browserInstance in browserInstances)
            {
                if (browserInstance.MainWindowTitle[..Math.Min(22, browserInstance.MainWindowTitle.Length)].StartsWith(pageTitle, StringComparison.InvariantCulture))
                {
                    return true;
                }
            }

            return false;
        }

        private static string GetDefaultBrowser()
        {
#if _WINDOWS
            const string userChoice = @"Software\Microsoft\Windows\Shell\Associations\UrlAssociations\http\UserChoice";
            string progId;

            using (RegistryKey userChoiceKey = Registry.CurrentUser.OpenSubKey(userChoice))
            {
                if (userChoiceKey == null)
                {
                    return string.Empty;
                }

                object progIdValue = userChoiceKey.GetValue("Progid");
                if (progIdValue == null)
                {
                    return string.Empty;
                }

                progId = progIdValue.ToString();

                const string exeSuffix = ".exe";
                string path = progId + @"\shell\open\command";
                using RegistryKey pathKey = Registry.ClassesRoot.OpenSubKey(path);
                if (pathKey == null)
                {
                    return string.Empty;
                }

                // Trim parameters.
                try
                {
#if NETCOREAPP3_1 || NET5_0
                    path = pathKey.GetValue(null).ToString().ToUpperInvariant().Replace("\"", string.Empty, StringComparison.InvariantCulture);
#endif
#if NETSTANDARD2_0
                    path = pathKey.GetValue(null).ToString().ToUpperInvariant().Replace("\"", string.Empty);
#endif

                    if (!path.EndsWith(exeSuffix, StringComparison.InvariantCultureIgnoreCase))
                    {
                        return path.Substring(0, path.LastIndexOf(exeSuffix, StringComparison.Ordinal) + exeSuffix.Length);
                    }
                }
                catch
                {
                    // Assume the registry value is set incorrectly, or some funky browser is used which currently is unknown.
                    throw;
                }
            }

#endif
#pragma warning disable IDE0022 // Use expression body for methods
            return string.Empty;
#pragma warning restore IDE0022 // Use expression body for methods
        }

        private static ProcessStartInfo GetBrowserProcessStartInfo(string fileName, string arguments)
        {
#pragma warning disable IDE0022 // Use expression body for methods
            return new ProcessStartInfo
            {
                CreateNoWindow = false,
                UseShellExecute = false,
                FileName = fileName,
                WindowStyle = ProcessWindowStyle.Normal,
                Arguments = arguments,
            };
#pragma warning restore IDE0022 // Use expression body for methods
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

            var defaultBrower = GetDefaultBrowser();

            if (!string.IsNullOrEmpty(defaultBrower))
            {
                if (defaultBrower.EndsWith("chrome.exe", StringComparison.InvariantCultureIgnoreCase))
                {
                    StartWebApp(url.ToString(), GetBrowserProcessStartInfo(defaultBrower, "--app=" + url.ToString()));
                    return;
                }
                else if (defaultBrower.EndsWith("firefox.exe", StringComparison.InvariantCultureIgnoreCase))
                {
                    StartWebApp(url.ToString(), GetBrowserProcessStartInfo(defaultBrower, "-new-window " + url.ToString()));
                    return;
                }
                else
                {
                    Process.Start(new ProcessStartInfo(url.ToString()) { UseShellExecute = true });
                }
            }
            else
            {
                Process.Start(new ProcessStartInfo(url.ToString()) { UseShellExecute = true });
            }
        }

        private static void StartWebApp(string url, ProcessStartInfo startInfo)
        {
#pragma warning disable IDE0022 // Use expression body for methods
            Task.Run(() =>
            {
                try
                {
                    using var process = Process.Start(startInfo);
                }
                catch (Exception)
                {
                    Process.Start(new ProcessStartInfo(url) { UseShellExecute = true });
                    throw;
                }
            });
#pragma warning restore IDE0022 // Use expression body for methods
        }

        private static async Task<bool> ServerIsRunning(string url)
        {
            try
            {
                using var httpClient = new HttpClient();
                var response = await httpClient.GetAsync(url);
                return response.IsSuccessStatusCode;
            }
            catch
            {
                return false;
            }
        }
    }
}
