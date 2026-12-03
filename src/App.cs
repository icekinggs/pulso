using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Net;
using System.Reflection;
using System.Security.Cryptography;
using System.Runtime.InteropServices;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Windows.Markup;
using System.Windows.Media;
using System.Windows.Shell;
using Microsoft.Win32;

[assembly: AssemblyTitle("Pulso")]
[assembly: AssemblyProduct("Pulso")]
[assembly: AssemblyCompany("DevStack")]
[assembly: AssemblyVersion("2.0.1.0")]
[assembly: AssemblyFileVersion("2.0.1.0")]

namespace Pulso
{
    public class Item : INotifyPropertyChanged
    {
        public Tweak T;
        public string Header { get; set; }
        public Visibility HeaderVis { get { return Header == null ? Visibility.Collapsed : Visibility.Visible; } }
        public string Nome { get { return T.Nome; } }
        public string Desc { get { return T.Desc; } }
        public string Tag { get { return T.Tag; } }
        bool sel, ativo;
        public bool Selecionado { get { return sel; } set { sel = value; On("Selecionado"); } }
        public bool Ativo { get { return ativo; } set { ativo = value; On("Ativo"); } }
        public event PropertyChangedEventHandler PropertyChanged;
        void On(string p) { var h = PropertyChanged; if (h != null) h(this, new PropertyChangedEventArgs(p)); }
    }

    public class MainUi
    {
        public readonly Window W;
        readonly List<Item> itens;
        bool busy;

        T F<T>(string n) where T : class { return (T)W.FindName(n); }

        public static Window Criar(bool instalar)
        {
            using (var s = Assembly.GetExecutingAssembly().GetManifestResourceStream("ui.xaml"))
                return new MainUi((Window)XamlReader.Load(s), instalar).W;
        }

        MainUi(Window w, bool instalar)
        {
            W = w;
            WindowChrome.SetWindowChrome(w, new WindowChrome { CaptionHeight = 40, ResizeBorderThickness = new Thickness(0), GlassFrameThickness = new Thickness(0, 0, 0, 1), CornerRadius = new CornerRadius(0), UseAeroCaptionButtons = false });
            foreach (var n in new[] { "BtnMin", "BtnFechar" }) WindowChrome.SetIsHitTestVisibleInChrome(F<Button>(n), true);
            F<TextBlock>("Versao").Text = "v" + Updater.Atual.ToString(3);
            F<Button>("BtnMin").Click += delegate { w.WindowState = WindowState.Minimized; };
            F<Button>("BtnFechar").Click += delegate { w.Close(); };
            w.SourceInitialized += delegate
            {
                int round = 2; // cantos arredondados no Windows 11; no 10 e ignorado
                DwmSetWindowAttribute(new WindowInteropHelper(w).Handle, 33, ref round, 4);
            };

            string grupo = null;
            itens = Engine.Tweaks.Select(t =>
            {
                var it = new Item { T = t, Selecionado = t.Padrao, Header = t.Grupo != grupo ? t.Grupo.ToUpperInvariant() : null };
                grupo = t.Grupo;
                return it;
            }).ToList();
            F<ItemsControl>("Lista").ItemsSource = itens;
            F<ItemsControl>("Medidor").ItemsSource = itens;

            F<Button>("BtnAplicar").Click += delegate { Aplicar(); };
            F<Button>("BtnDesfazer").Click += delegate { Run(() => { Engine.Undo(); return Engine.Status(); }, "Voltando tudo como era…", "Tudo voltou ao que era antes."); };
            F<Button>("BtnReiniciar").Click += delegate
            {
                if (MessageBox.Show(w, "Salve o que estiver aberto. O PC vai reiniciar em 5 segundos.", "Pulso", MessageBoxButton.OKCancel, MessageBoxImage.Information) == MessageBoxResult.OK)
                    Process.Start(new ProcessStartInfo("shutdown.exe", "/r /t 5") { CreateNoWindow = true, UseShellExecute = false });
            };
            F<Button>("BtnInstalar").Click += delegate { Instalar(); };

            if (instalar)
            {
                F<FrameworkElement>("PainelApp").Visibility = Visibility.Collapsed;
                F<FrameworkElement>("PainelInstalar").Visibility = Visibility.Visible;
                if (Installer.Instalado()) F<Button>("BtnInstalar").Content = "Atualizar";
                return;
            }
            w.ContentRendered += async delegate
            {
                var hw = await Task.Run(() => Engine.Info());
                F<TextBlock>("HwCpu").Text = hw.Cpu; F<TextBlock>("HwGpu").Text = hw.Gpu;
                F<TextBlock>("HwRam").Text = hw.Ram; F<TextBlock>("HwWin").Text = hw.Windows;
                notebook = hw.Notebook;
            };
            w.ContentRendered += delegate { Run(Engine.Status, "Lendo seu PC…", null); };
            w.ContentRendered += async delegate
            {
                Updater.Info nova = null;
                try { nova = await Task.Run(() => Updater.Verificar()); } catch { } // sem internet: segue sem avisar
                if (nova == null) return;
                F<TextBlock>("AtualizacaoTexto").Text = "Versão " + nova.Versao.ToString(3) + " disponível";
                F<FrameworkElement>("Atualizacao").Visibility = Visibility.Visible;
                var b = F<Button>("BtnAtualizar");
                b.Click += async delegate
                {
                    b.IsEnabled = false;
                    F<TextBlock>("AtualizacaoTexto").Text = "Baixando a versão " + nova.Versao.ToString(3) + "…";
                    try { await Task.Run(() => Updater.Baixar(nova)); w.Close(); }
                    catch (Exception e)
                    {
                        b.IsEnabled = true;
                        F<TextBlock>("AtualizacaoTexto").Text = "Versão " + nova.Versao.ToString(3) + " disponível";
                        Msg("Não deu para atualizar: " + e.Message, true);
                    }
                };
            };
        }

        bool notebook;

        void Aplicar()
        {
            var ids = itens.Where(i => i.Selecionado).Select(i => i.T.Id).ToList();
            if (ids.Count == 0) { Msg("Ligue pelo menos um ajuste.", true); return; }
            Run(() =>
            {
                Engine.Apply(ids, s => W.Dispatcher.Invoke(new Action(() => Msg(s, false))));
                return Engine.Status();
            }, "Aplicando…", "Ajustes aplicados.");
        }

        async void Run(Func<Dictionary<string, bool>> acao, string texto, string depois)
        {
            if (busy) return;
            busy = true;
            SetEnabled(false);
            Msg(texto, false);
            try
            {
                var st = await Task.Run(acao);
                Render(st);
                Msg(depois, false);
                if (depois != null) F<FrameworkElement>("Aviso").Visibility = Visibility.Visible;
            }
            catch (Exception e)
            {
                Msg("Não deu certo: " + e.Message, true);
            }
            finally
            {
                busy = false;
                SetEnabled(true);
                F<Button>("BtnDesfazer").IsEnabled = Engine.Otimizado();
            }
        }

        void SetEnabled(bool on)
        {
            F<Button>("BtnAplicar").IsEnabled = on;
            F<Button>("BtnDesfazer").IsEnabled = on;
            F<ItemsControl>("Lista").IsEnabled = on;
        }

        void Msg(string s, bool erro)
        {
            var m = F<TextBlock>("Msg");
            m.Text = s ?? "";
            m.Foreground = erro ? new SolidColorBrush(Color.FromRgb(0xFF, 0x7A, 0x6B)) : (Brush)W.FindResource("Muted");
        }

        void Render(Dictionary<string, bool> st)
        {
            foreach (var i in itens) i.Ativo = st[i.T.Id];
            int n = itens.Count(i => i.Ativo), total = itens.Count;
            F<TextBlock>("Contagem").Text = n + " de " + total + " ajustes ativos";
            bool tudo = n == total;
            F<TextBlock>("Titulo").Text = tudo ? "Pronto para jogar" : n == 0 ? "Vamos acelerar esse PC" : "Seu PC pode render mais";
            F<TextBlock>("Lede").Text = (tudo
                ? "Todos os ajustes estão ativos. Driver de vídeo atualizado e a configuração gráfica do jogo cuidam do resto."
                : "Ligue os ajustes ao lado e otimize com um clique. Dá para desfazer quando quiser.")
                + (notebook ? " No notebook, jogue na tomada." : "");
        }

        void Instalar()
        {
            var b = F<Button>("BtnInstalar");
            b.IsEnabled = false;
            try
            {
                var exe = Installer.Instalar(F<CheckBox>("ChkAtalho").IsChecked == true);
                Process.Start(exe);
                W.Close();
            }
            catch (Exception e)
            {
                b.IsEnabled = true;
                var m = F<TextBlock>("MsgInstalar");
                m.Text = e is IOException ? "Feche o Pulso que está aberto e tente de novo." : "Não deu para instalar: " + e.Message;
                m.Foreground = new SolidColorBrush(Color.FromRgb(0xFF, 0x7A, 0x6B));
            }
        }

        [DllImport("dwmapi.dll")]
        static extern int DwmSetWindowAttribute(IntPtr hwnd, int attr, ref int value, int size);
    }

    public static class Installer
    {
        public static readonly string Dir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles), "Pulso");
        public static readonly string Exe = Path.Combine(Dir, "Pulso.exe");
        const string UninstKey = @"SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall\Pulso";
        static string Menu { get { return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.CommonPrograms), "Pulso.lnk"); } }
        static string Desktop { get { return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.CommonDesktopDirectory), "Pulso.lnk"); } }

        public static bool Instalado() { return File.Exists(Exe); }
        public static bool TemAtalhoDesktop() { return File.Exists(Desktop); }
        public static bool RodandoInstalado()
        {
            return string.Equals(Path.GetFullPath(Assembly.GetExecutingAssembly().Location), Path.GetFullPath(Exe), StringComparison.OrdinalIgnoreCase);
        }

        public static string Instalar(bool atalhoDesktop)
        {
            Directory.CreateDirectory(Dir);
            File.Copy(Assembly.GetExecutingAssembly().Location, Exe, true);
            Atalho(Menu);
            if (atalhoDesktop) Atalho(Desktop);
            using (var root = RegistryKey.OpenBaseKey(RegistryHive.LocalMachine, RegistryView.Registry64))
            using (var k = root.CreateSubKey(UninstKey))
            {
                k.SetValue("DisplayName", "Pulso");
                k.SetValue("DisplayVersion", Assembly.GetExecutingAssembly().GetName().Version.ToString(3));
                k.SetValue("Publisher", "DevStack");
                k.SetValue("DisplayIcon", Exe);
                k.SetValue("InstallLocation", Dir);
                k.SetValue("UninstallString", "\"" + Exe + "\" --desinstalar");
                k.SetValue("NoModify", 1, RegistryValueKind.DWord);
                k.SetValue("NoRepair", 1, RegistryValueKind.DWord);
                k.SetValue("EstimatedSize", (int)(new FileInfo(Exe).Length / 1024) + 1, RegistryValueKind.DWord);
            }
            return Exe;
        }

        static void Atalho(string lnk)
        {
            dynamic sh = Activator.CreateInstance(Type.GetTypeFromProgID("WScript.Shell"));
            var l = sh.CreateShortcut(lnk);
            l.TargetPath = Exe;
            l.WorkingDirectory = Dir;
            l.Description = "Otimizador de PC para jogos";
            l.Save();
        }

        public static void Desinstalar()
        {
            if (MessageBox.Show("Remover o Pulso? Os ajustes que ele fez serão desfeitos.", "Pulso", MessageBoxButton.YesNo, MessageBoxImage.Question) != MessageBoxResult.Yes) return;
            try { Engine.Undo(); } catch { }
            foreach (var f in new[] { Menu, Desktop }) if (File.Exists(f)) File.Delete(f);
            using (var root = RegistryKey.OpenBaseKey(RegistryHive.LocalMachine, RegistryView.Registry64)) root.DeleteSubKeyTree(UninstKey, false);
            try { Directory.Delete(Path.GetDirectoryName(Engine.BackupFile), true); } catch { }
            // O exe nao consegue apagar a si mesmo enquanto roda: um cmd apaga a pasta logo depois que ele fechar.
            Process.Start(new ProcessStartInfo("cmd.exe", "/c timeout /t 2 /nobreak >nul & rmdir /s /q \"" + Dir + "\"") { CreateNoWindow = true, UseShellExecute = false });
            MessageBox.Show("Pulso removido. Reinicie o PC para os valores originais valerem.", "Pulso", MessageBoxButton.OK, MessageBoxImage.Information);
        }
    }

    public static class Updater
    {
        // Repositorio publico no GitHub: o app le versao.txt e baixa dist/Pulso-Setup.exe de la.
        public const string Repo = "icekinggs/pulso";
        const string Base = "https://raw.githubusercontent.com/" + Repo + "/main/";

        public class Info { public Version Versao; public string Sha256; }

        public static Version Atual
        {
            get { var v = Assembly.GetExecutingAssembly().GetName().Version; return new Version(v.Major, v.Minor, v.Build); }
        }

        static WebClient Cliente()
        {
            ServicePointManager.SecurityProtocol |= SecurityProtocolType.Tls12; // exe sem alvo de framework nasce sem TLS 1.2
            var wc = new WebClient();
            wc.Headers[HttpRequestHeader.UserAgent] = "Pulso";
            wc.Headers[HttpRequestHeader.CacheControl] = "no-cache";
            return wc;
        }

        // Formato de versao.txt: linha 1 = versao (2.0.1), linha 2 = sha256 do exe.
        public static Info Parse(string texto)
        {
            var l = texto.Replace("\r", "").Split('\n');
            Version v;
            if (l.Length < 2 || !Version.TryParse(l[0].Trim(), out v) || l[1].Trim().Length != 64) return null;
            return new Info { Versao = new Version(v.Major, v.Minor, Math.Max(v.Build, 0)), Sha256 = l[1].Trim().ToLowerInvariant() };
        }

        public static Info Verificar()
        {
            using (var wc = Cliente())
            {
                var i = Parse(wc.DownloadString(Base + "versao.txt?t=" + DateTime.UtcNow.Ticks));
                return i != null && i.Versao > Atual ? i : null;
            }
        }

        public static void Baixar(Info i)
        {
            var tmp = Path.Combine(Path.GetTempPath(), "Pulso-Setup-" + i.Versao.ToString(3) + ".exe");
            using (var wc = Cliente()) wc.DownloadFile(Base + "dist/Pulso-Setup.exe?t=" + DateTime.UtcNow.Ticks, tmp);
            string hash;
            using (var sha = SHA256.Create()) using (var f = File.OpenRead(tmp))
                hash = BitConverter.ToString(sha.ComputeHash(f)).Replace("-", "").ToLowerInvariant();
            if (hash != i.Sha256)
            {
                File.Delete(tmp);
                throw new Exception("o arquivo baixado não confere. Tente de novo em alguns minutos.");
            }
            Process.Start(tmp, "--atualizar " + Process.GetCurrentProcess().Id);
        }

        // Roda no exe novo: espera o antigo fechar, se instala por cima e abre a versao instalada.
        public static void Aplicar(int pidAntigo)
        {
            try { Process.GetProcessById(pidAntigo).WaitForExit(15000); } catch (ArgumentException) { }
            for (int tentativa = 0; ; tentativa++)
            {
                try { Installer.Instalar(Installer.TemAtalhoDesktop()); break; }
                catch (IOException) { if (tentativa >= 10) throw; System.Threading.Thread.Sleep(500); }
            }
            Process.Start(Installer.Exe);
        }
    }

    public static class Program
    {
        [STAThread]
        public static void Main(string[] args)
        {
            if (args.Contains("--desinstalar")) { Installer.Desinstalar(); return; }
            int pid;
            if (args.Length == 2 && args[0] == "--atualizar" && int.TryParse(args[1], out pid))
            {
                try { Updater.Aplicar(pid); }
                catch (Exception e) { MessageBox.Show("Não deu para atualizar o Pulso: " + e.Message, "Pulso", MessageBoxButton.OK, MessageBoxImage.Error); }
                return;
            }
            new Application().Run(MainUi.Criar(!Installer.RodandoInstalado()));
        }
    }
}
