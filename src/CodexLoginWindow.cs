using System;
using System.Diagnostics;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Shell;
using System.Windows.Threading;

namespace AIMeter
{
    /// <summary>
    /// Adds a ChatGPT account to AI Meter: runs "codex login" with its own CODEX_HOME, so Codex saves the sign-in in a
    /// folder of its own and every account keeps its own limits, threads and history. Codex handles authentication;
    /// this window only shows the page it opens and waits for the sign-in to be saved.
    /// </summary>
    internal sealed class CodexLoginWindow : Window
    {
        private const string InstallPage = "https://github.com/openai/codex";

        private readonly TextBox nameBox;
        private readonly TextBlock info, status, hint;
        private readonly Button primary, installLink;
        private readonly DispatcherTimer poll;
        private Action primaryAction;
        private Process cli;
        private string home, signInPage;
        private bool closed;

        /// <summary>Raised once Codex has saved the sign-in, so the new account can get its card at once.</summary>
        public event Action SignedIn;

        public CodexLoginWindow()
        {
            Title = L.T("Add a ChatGPT account");
            Width = 480;
            SizeToContent = SizeToContent.Height;
            ResizeMode = ResizeMode.NoResize;
            WindowStartupLocation = WindowStartupLocation.CenterScreen;
            FontFamily = Theme.Font;
            UseLayoutRounding = true;
            Icon = Controller.AppIconImage();
            Program.Brand(this);
            WindowChrome.SetWindowChrome(this, new WindowChrome { CaptionHeight = 32, GlassFrameThickness = new Thickness(-1), UseAeroCaptionButtons = true, ResizeBorderThickness = new Thickness(0) });
            SourceInitialized += (o, e) => Ui.ApplyBackdrop(this, 2, false);

            var root = new StackPanel { Margin = new Thickness(24, 40, 24, 24) };
            var h = Ui.Text(Title, 20, "Text", FontWeights.SemiBold);
            h.FontFamily = Theme.DisplayFont;
            root.Children.Add(h);
            info = Ui.Text(L.T("Codex keeps one account per folder. Signing in here saves a second ChatGPT account beside the one you already use, and AI Meter shows a card for each, with its own limits."), 13, "Text2");
            info.TextWrapping = TextWrapping.Wrap;
            info.TextTrimming = TextTrimming.None;
            info.Margin = new Thickness(0, 8, 0, 16);
            root.Children.Add(info);

            var nameLabel = Ui.Text(L.T("Name, which appears on the card"), 13, "Text2");
            nameLabel.Margin = new Thickness(0, 0, 0, 6);
            root.Children.Add(nameLabel);
            nameBox = new TextBox
            {
                BorderThickness = new Thickness(0), Background = System.Windows.Media.Brushes.Transparent,
                FontSize = 14, Padding = new Thickness(0), Text = CodexProvider.SuggestAccountName(Probe.Home),
            };
            nameBox.SetResourceReference(Control.ForegroundProperty, "Text");
            nameBox.SetResourceReference(TextBox.CaretBrushProperty, "Text");
            var frame = new Border { CornerRadius = new CornerRadius(4), BorderThickness = new Thickness(1, 1, 1, 2), Padding = new Thickness(10, 6, 10, 6), Child = nameBox };
            frame.SetResourceReference(Border.BackgroundProperty, "Control");
            frame.SetResourceReference(Border.BorderBrushProperty, "ControlStroke");
            nameBox.GotKeyboardFocus += (o, e) => frame.SetResourceReference(Border.BorderBrushProperty, "Accent");
            nameBox.LostKeyboardFocus += (o, e) => frame.SetResourceReference(Border.BorderBrushProperty, "ControlStroke");
            root.Children.Add(frame);

            hint = Ui.Text("", 12, "Text3");
            hint.TextWrapping = TextWrapping.Wrap;
            hint.TextTrimming = TextTrimming.None;
            hint.Margin = new Thickness(2, 6, 0, 16);
            root.Children.Add(hint);

            status = Ui.Text("", 12, "Text3");
            status.TextWrapping = TextWrapping.Wrap;
            status.TextTrimming = TextTrimming.None;
            status.Margin = new Thickness(0, 0, 0, 16);
            root.Children.Add(status);
            installLink = new Button { Content = L.T("How to install Codex"), Padding = new Thickness(0, 0, 4, 1), FontSize = 13, HorizontalAlignment = HorizontalAlignment.Left, Margin = new Thickness(0, 0, 0, 16), Visibility = Visibility.Collapsed };
            installLink.SetResourceReference(StyleProperty, "LinkButton");
            installLink.Click += (o, e) => { try { Process.Start(InstallPage); } catch (Exception) { } };
            root.Children.Add(installLink);

            var buttons = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right };
            primary = new Button { Margin = new Thickness(0, 0, 8, 0) };
            primary.SetResourceReference(StyleProperty, "AccentButton");
            primary.Click += (o, e) => { if (primaryAction != null) primaryAction(); };
            var cancel = new Button { Content = L.T("Cancel") };
            cancel.SetResourceReference(StyleProperty, "StdButton");
            cancel.Click += (o, e) => Close();
            buttons.Children.Add(primary);
            buttons.Children.Add(cancel);
            root.Children.Add(buttons);
            Content = root;

            poll = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(700) };
            poll.Tick += (o, e) => Check();
            nameBox.TextChanged += (o, e) => { Primary(); ShowTarget(); };
            Closed += (o, e) => { closed = true; Stop(); };
            ShowTarget();
            Primary();
            Loaded += (o, e) => nameBox.Focus();
        }

        /// <summary>The folder the typed name maps to, and what is wrong with the name when it cannot be used.</summary>
        private void ShowTarget()
        {
            string name = nameBox.Text == null ? "" : nameBox.Text.Trim();
            bool valid = CodexProvider.ValidAccountName(name);
            hint.Text = valid
                ? L.T("Signs in to ") + CodexProvider.AccountHome(Probe.Home, name)
                : L.T("Use letters, digits, a dash or an underscore.");
            primary.IsEnabled = valid;
        }

        /// <summary>Start "codex login" for the typed name, or explain what to do when Codex is not found.</summary>
        private void Start()
        {
            Stop();
            signInPage = null;
            string name = nameBox.Text == null ? "" : nameBox.Text.Trim();
            if (!CodexProvider.ValidAccountName(name)) { ShowTarget(); return; }
            home = CodexProvider.AccountHome(Probe.Home, name);
            string exe = CodexProvider.CodexPath();
            installLink.Visibility = exe == null ? Visibility.Visible : Visibility.Collapsed;
            if (exe == null)
            {
                info.Text = L.T("AI Meter reads real-time limits through the Codex sign-in. Install Codex (npm install -g @openai/codex), or open the Code tab of the ChatGPT app once so that it downloads Codex, then try again.");
                status.Text = L.T("Codex was not found on this PC");
                Primary(L.T("Try again"), Start);
                return;
            }

            try { Directory.CreateDirectory(home); }
            catch (IOException)
            {
                status.Text = L.T("This folder cannot be created. Try another name.");
                Primary(L.T("Try again"), Start);
                return;
            }
            catch (UnauthorizedAccessException)
            {
                status.Text = L.T("This folder cannot be created. Try another name.");
                Primary(L.T("Try again"), Start);
                return;
            }

            info.Text = L.T("Sign in to the other ChatGPT account on the page that opens in the browser");
            status.Text = L.T("Opening the sign-in page…");
            Primary(L.T("Open the sign-in page"), OpenPage);
            primary.IsEnabled = false;
            nameBox.IsEnabled = false;

            var psi = Command(exe, home);
            psi.UseShellExecute = false;
            psi.CreateNoWindow = true;
            psi.WindowStyle = ProcessWindowStyle.Hidden;
            psi.RedirectStandardInput = psi.RedirectStandardOutput = psi.RedirectStandardError = true;
            psi.StandardOutputEncoding = psi.StandardErrorEncoding = new UTF8Encoding(false);
            var p = new Process { StartInfo = psi, EnableRaisingEvents = true };
            DataReceivedEventHandler read = (o, e) => { if (e.Data != null) Dispatcher.BeginInvoke(new Action(() => Output(p, e.Data))); };
            p.OutputDataReceived += read;
            p.ErrorDataReceived += read;
            p.Exited += (o, e) => Dispatcher.BeginInvoke(new Action(() => Finished(p)));
            try { p.Start(); }
            catch (System.ComponentModel.Win32Exception)
            {
                status.Text = L.T("Sign-in did not complete. Try again.");
                nameBox.IsEnabled = true;
                Primary(L.T("Try again"), Start);
                return;
            }
            cli = p;
            p.BeginOutputReadLine();
            p.BeginErrorReadLine();
            poll.Start();
        }

        /// <summary>
        /// The command that signs in to that folder. A codex.cmd shim needs cmd.exe in front of it; the executable the
        /// ChatGPT app bundles is started directly.
        /// </summary>
        private static ProcessStartInfo Command(string exe, string home)
        {
            bool shim = exe.EndsWith(".cmd", StringComparison.OrdinalIgnoreCase) || exe.EndsWith(".bat", StringComparison.OrdinalIgnoreCase);
            var psi = shim
                ? new ProcessStartInfo("cmd.exe", "/c \"\"" + exe + "\" login\"")
                : new ProcessStartInfo(exe, "login");
            // Codex reads and writes the account in this folder only.
            psi.EnvironmentVariables["CODEX_HOME"] = home;
            return psi;
        }

        /// <summary>Codex prints the address of its sign-in page; it also opens the browser by itself.</summary>
        private void Output(Process p, string line)
        {
            if (p != cli || signInPage != null) return;
            var m = Regex.Match(line, @"https://\S+");
            if (!m.Success) return;
            signInPage = m.Value;
            primary.IsEnabled = true;
            status.Text = L.T("Waiting for the sign-in in the browser…");
        }

        private void OpenPage()
        {
            if (signInPage == null) return;
            try { Process.Start(signInPage); }
            catch (Exception) { }
        }

        /// <summary>Codex saves auth.json in the account's folder when the page has handed the sign-in back.</summary>
        private void Check()
        {
            if (closed || home == null) return;
            if (!File.Exists(Path.Combine(home, "auth.json"))) return;
            if (cli == null || cli.HasExited) return;
            Done();
        }

        private async void Finished(Process p)
        {
            if (p != cli || closed) return;
            int code = p.ExitCode;
            cli = null;
            p.Dispose();
            poll.Stop();
            if (code == 0 && File.Exists(Path.Combine(home, "auth.json")))
            {
                await Done();
                return;
            }
            nameBox.IsEnabled = true;
            status.Text = L.T("Sign-in did not complete. Try again.");
            Primary(L.T("Try again"), Start);
        }

        /// <summary>Stop the CLI, say so and close, so that the card is there as soon as the window has gone.</summary>
        private async System.Threading.Tasks.Task Done()
        {
            Stop();
            status.Text = L.T("Connected.");
            primary.IsEnabled = false;
            info.Text = L.F("{0} now has its own card, with its own limits and threads.", home);
            if (SignedIn != null) SignedIn();
            await System.Threading.Tasks.Task.Delay(900);
            Close();
        }

        /// <summary>The main button changes with the step: sign in, open the page again, or try again.</summary>
        private void Primary(string text, Action action)
        {
            primaryAction = action;
            primary.Content = text;
            primary.IsEnabled = true;
        }

        /// <summary>The button of the first step, which reads the typed name.</summary>
        private void Primary()
        {
            Primary(L.T("Sign in"), Start);
            string name = nameBox.Text == null ? "" : nameBox.Text.Trim();
            primary.IsEnabled = CodexProvider.ValidAccountName(name);
        }

        /// <summary>End a sign-in still in progress, for instance when the window is closed.</summary>
        private void Stop()
        {
            poll.Stop();
            var p = cli;
            cli = null;
            if (p == null) return;
            try { if (!p.HasExited) p.Kill(); }
            catch (InvalidOperationException) { }
            catch (System.ComponentModel.Win32Exception) { }
            p.Dispose();
        }
    }
}
