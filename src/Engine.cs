using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Management;
using System.Text;
using System.Text.RegularExpressions;
using Microsoft.Win32;

namespace Pulso
{
    public class RegVal
    {
        public RegistryHive Hive; public string Key; public string Name; public object Value; public RegistryValueKind Kind;
        public RegVal(RegistryHive h, string k, string n, object v, RegistryValueKind kind) { Hive = h; Key = k; Name = n; Value = v; Kind = kind; }
    }

    public class Tweak
    {
        public string Id, Nome, Desc, Grupo, Tag;
        public bool Padrao = true, Energia;
        public Func<List<RegVal>> Regs;
    }

    public class Hardware { public string Cpu = "—", Gpu = "—", Ram = "—", Windows = "—"; public bool Notebook; }

    // Valores originais de tudo que o Pulso mudou. So o primeiro original de cada valor e guardado.
    public class Backup
    {
        public Dictionary<string, string> Regs = new Dictionary<string, string>();
        public string PowerOld, PowerNew;
        public bool Vazio { get { return Regs.Count == 0 && PowerOld == null; } }
    }

    public static class Engine
    {
        public static string BackupFile = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData), @"Pulso\backup.txt");
        const RegistryHive LM = RegistryHive.LocalMachine, CU = RegistryHive.CurrentUser;
        const string MM = @"SOFTWARE\Microsoft\Windows NT\CurrentVersion\Multimedia\SystemProfile";
        const string Ultimate = "e9a42b02-d5df-448d-aa00-03f14749eb61";
        static readonly Regex GuidRx = new Regex(@"[0-9a-fA-F]{8}-[0-9a-fA-F]{4}-[0-9a-fA-F]{4}-[0-9a-fA-F]{4}-[0-9a-fA-F]{12}");
        static readonly CultureInfo Inv = CultureInfo.InvariantCulture;

        static RegVal D(RegistryHive h, string k, string n, int v) { return new RegVal(h, k, n, v, RegistryValueKind.DWord); }
        static RegVal S(RegistryHive h, string k, string n, string v) { return new RegVal(h, k, n, v, RegistryValueKind.String); }
        static List<RegVal> L(params RegVal[] r) { return r.ToList(); }

        public static readonly Tweak[] Tweaks =
        {
            new Tweak { Id = "energia", Grupo = "Sistema", Tag = "FPS", Energia = true,
                Nome = "Energia no máximo", Desc = "Processador sempre no clock máximo, sem economia de energia.",
                Regs = () => L(D(LM, @"SYSTEM\CurrentControlSet\Control\Power\PowerThrottling", "PowerThrottlingOff", 1)) },
            new Tweak { Id = "prioridade", Grupo = "Sistema", Tag = "FPS",
                Nome = "Prioridade para jogos", Desc = "O Windows entrega mais processador e placa de vídeo ao jogo.",
                Regs = () => L(
                    D(LM, MM, "SystemResponsiveness", 10),
                    D(LM, MM + @"\Tasks\Games", "GPU Priority", 8),
                    D(LM, MM + @"\Tasks\Games", "Priority", 6),
                    S(LM, MM + @"\Tasks\Games", "Scheduling Category", "High"),
                    S(LM, MM + @"\Tasks\Games", "SFIO Priority", "High"),
                    D(LM, @"SYSTEM\CurrentControlSet\Control\PriorityControl", "Win32PrioritySeparation", 0x26)) },
            new Tweak { Id = "modojogo", Grupo = "Sistema", Tag = "estabilidade",
                Nome = "Modo de Jogo", Desc = "Segura atualizações e notificações do Windows durante a partida.",
                Regs = () => L(D(CU, @"Software\Microsoft\GameBar", "AllowAutoGameMode", 1), D(CU, @"Software\Microsoft\GameBar", "AutoGameModeEnabled", 1)) },
            new Tweak { Id = "gamedvr", Grupo = "Gráficos", Tag = "FPS",
                Nome = "Gravação do Xbox desligada", Desc = "Desliga a gravação de tela escondida do Xbox Game Bar.",
                Regs = () => L(D(CU, @"System\GameConfigStore", "GameDVR_Enabled", 0), D(CU, @"Software\Microsoft\Windows\CurrentVersion\GameDVR", "AppCaptureEnabled", 0)) },
            new Tweak { Id = "hags", Grupo = "Gráficos", Tag = "latência",
                Nome = "GPU gerencia a própria memória", Desc = "Agendamento por hardware: menos atraso em placas compatíveis.",
                Regs = () => L(D(LM, @"SYSTEM\CurrentControlSet\Control\GraphicsDrivers", "HwSchMode", 2)) },
            new Tweak { Id = "janela", Grupo = "Gráficos", Tag = "FPS",
                Nome = "Jogos em janela otimizados", Desc = "Janela sem borda com o mesmo desempenho da tela cheia.",
                Regs = Janela },
            new Tweak { Id = "visual", Grupo = "Gráficos", Tag = "fluidez",
                Nome = "Windows mais leve", Desc = "Sem transparência e animações. Faz mais diferença em PCs fracos.",
                Regs = () => L(
                    D(CU, @"Software\Microsoft\Windows\CurrentVersion\Themes\Personalize", "EnableTransparency", 0),
                    S(CU, @"Control Panel\Desktop\WindowMetrics", "MinAnimate", "0"),
                    D(CU, @"Software\Microsoft\Windows\CurrentVersion\Explorer\Advanced", "TaskbarAnimations", 0),
                    D(CU, @"Software\Microsoft\Windows\CurrentVersion\Explorer\VisualEffects", "VisualFXSetting", 3)) },
            new Tweak { Id = "rede", Grupo = "Rede e controle", Tag = "ping",
                Nome = "Rede com menos atraso", Desc = "Pacotes saem na hora, sem fila e sem limite de rede do Windows.",
                Regs = Rede },
            new Tweak { Id = "mouse", Grupo = "Rede e controle", Tag = "mira", Padrao = false,
                Nome = "Mouse sem aceleração", Desc = "O mesmo gesto da mão vira sempre o mesmo movimento na tela.",
                Regs = () => L(
                    S(CU, @"Control Panel\Mouse", "MouseSpeed", "0"),
                    S(CU, @"Control Panel\Mouse", "MouseThreshold1", "0"),
                    S(CU, @"Control Panel\Mouse", "MouseThreshold2", "0")) },
        };

        static List<RegVal> Janela()
        {
            const string k = @"Software\Microsoft\DirectX\UserGpuPreferences";
            var cur = (Read(CU, k, "DirectXUserGlobalSettings") as string) ?? "";
            if (!cur.Contains("SwapEffectUpgradeEnable=1;")) cur = Regex.Replace(cur, @"SwapEffectUpgradeEnable=\d;", "") + "SwapEffectUpgradeEnable=1;";
            return L(S(CU, k, "DirectXUserGlobalSettings", cur));
        }

        // Nagle desligado so nas placas de rede com IP (as que de fato sao usadas).
        static List<RegVal> Rede()
        {
            var l = L(D(LM, MM, "NetworkThrottlingIndex", -1)); // -1 = 0xFFFFFFFF, sem limite
            const string ifs = @"SYSTEM\CurrentControlSet\Services\Tcpip\Parameters\Interfaces";
            using (var root = Root(LM))
            using (var k = root.OpenSubKey(ifs))
            {
                if (k == null) return l;
                foreach (var g in k.GetSubKeyNames())
                    using (var s = k.OpenSubKey(g))
                    {
                        if (s == null) continue;
                        var ips = new List<string>();
                        var dhcp = s.GetValue("DhcpIPAddress") as string; if (dhcp != null) ips.Add(dhcp);
                        var fixos = s.GetValue("IPAddress") as string[]; if (fixos != null) ips.AddRange(fixos);
                        if (!ips.Any(ip => ip.Length > 0 && ip != "0.0.0.0")) continue;
                        l.Add(D(LM, ifs + "\\" + g, "TcpAckFrequency", 1));
                        l.Add(D(LM, ifs + "\\" + g, "TCPNoDelay", 1));
                    }
            }
            return l;
        }

        // Visao 64 bits explicita: sem isso o Windows redireciona HKLM\SOFTWARE para Wow6432Node.
        static RegistryKey Root(RegistryHive h) { return RegistryKey.OpenBaseKey(h, RegistryView.Registry64); }

        static object Read(RegistryHive h, string key, string name)
        {
            using (var root = Root(h))
            using (var k = root.OpenSubKey(key))
                return k == null ? null : k.GetValue(name, null, RegistryValueOptions.DoNotExpandEnvironmentNames);
        }

        static void Set(Backup b, RegVal r)
        {
            var id = r.Hive + "\t" + r.Key + "\t" + r.Name;
            using (var root = Root(r.Hive))
            {
                if (!b.Regs.ContainsKey(id))
                    using (var k = root.OpenSubKey(r.Key))
                    {
                        var old = k == null ? null : k.GetValue(r.Name, null, RegistryValueOptions.DoNotExpandEnvironmentNames);
                        b.Regs[id] = old == null ? "0\t\t" : "1\t" + k.GetValueKind(r.Name) + "\t" + Enc(old, k.GetValueKind(r.Name));
                    }
                using (var k = root.CreateSubKey(r.Key)) k.SetValue(r.Name, r.Value, r.Kind);
            }
        }

        static void RestoreRegs(Backup b)
        {
            foreach (var kv in b.Regs)
            {
                var p = kv.Key.Split('\t'); var v = kv.Value.Split('\t');
                using (var root = Root((RegistryHive)Enum.Parse(typeof(RegistryHive), p[0])))
                {
                    if (v[0] == "1")
                    {
                        var kind = (RegistryValueKind)Enum.Parse(typeof(RegistryValueKind), v[1]);
                        using (var k = root.CreateSubKey(p[1])) k.SetValue(p[2], Dec(v[2], kind), kind);
                    }
                    else
                        using (var k = root.OpenSubKey(p[1], true)) if (k != null) k.DeleteValue(p[2], false);
                }
            }
        }

        static string B64(string s) { return Convert.ToBase64String(Encoding.UTF8.GetBytes(s)); }
        static string U64(string s) { return Encoding.UTF8.GetString(Convert.FromBase64String(s)); }
        static string Enc(object v, RegistryValueKind k)
        {
            if (k == RegistryValueKind.MultiString) return B64(string.Join("\0", (string[])v));
            if (k == RegistryValueKind.Binary || k == RegistryValueKind.None) return Convert.ToBase64String((byte[])v);
            return B64(Convert.ToString(v, Inv));
        }
        static object Dec(string s, RegistryValueKind k)
        {
            switch (k)
            {
                case RegistryValueKind.DWord: return int.Parse(U64(s), Inv);
                case RegistryValueKind.QWord: return long.Parse(U64(s), Inv);
                case RegistryValueKind.MultiString: return U64(s).Split('\0');
                case RegistryValueKind.Binary: case RegistryValueKind.None: return Convert.FromBase64String(s);
                default: return U64(s);
            }
        }

        public static Backup Load()
        {
            var b = new Backup();
            if (!File.Exists(BackupFile)) return b;
            foreach (var line in File.ReadAllLines(BackupFile))
            {
                var f = line.Split('\t');
                if (f[0] == "R" && f.Length == 7) b.Regs[f[1] + "\t" + f[2] + "\t" + f[3]] = f[4] + "\t" + f[5] + "\t" + f[6];
                else if (f[0] == "P" && f.Length == 3) { b.PowerOld = f[1] == "" ? null : f[1]; b.PowerNew = f[2] == "" ? null : f[2]; }
            }
            return b;
        }
        static void Save(Backup b)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(BackupFile));
            var lines = b.Regs.Select(kv => "R\t" + kv.Key + "\t" + kv.Value).ToList();
            if (b.PowerOld != null) lines.Add("P\t" + b.PowerOld + "\t" + (b.PowerNew ?? ""));
            var tmp = BackupFile + ".tmp";
            File.WriteAllLines(tmp, lines);
            if (File.Exists(BackupFile)) File.Delete(BackupFile);
            File.Move(tmp, BackupFile);
        }

        static string Run(string file, string args)
        {
            var psi = new ProcessStartInfo(file, args) { UseShellExecute = false, CreateNoWindow = true, RedirectStandardOutput = true, RedirectStandardError = true };
            using (var p = Process.Start(psi))
            {
                var o = p.StandardOutput.ReadToEnd();
                p.WaitForExit();
                return o;
            }
        }
        static string Guid(string s) { var m = GuidRx.Match(s ?? ""); return m.Success ? m.Value.ToLowerInvariant() : null; }
        static string ActivePlan() { return Guid(Run("powercfg", "/getactivescheme")); }

        static void SetPower(Backup b)
        {
            if (b.PowerOld == null) b.PowerOld = ActivePlan();
            var plan = b.PowerNew;
            if (plan == null || !Run("powercfg", "/list").ToLowerInvariant().Contains(plan))
            {
                // Desempenho Maximo. Se o Windows nao deixar criar, usa Alto Desempenho.
                plan = Guid(Run("powercfg", "-duplicatescheme " + Ultimate));
                if (plan != null) { Run("powercfg", "-changename " + plan + " \"Pulso - Jogos\""); b.PowerNew = plan; }
            }
            Run("powercfg", "-setactive " + (plan ?? "SCHEME_MIN"));
        }
        static bool PowerAtivo(Backup b)
        {
            var a = ActivePlan();
            return a != null && (a == b.PowerNew || a == Guid(Run("powercfg", "/query SCHEME_MIN")));
        }

        static void PontoRestauracao()
        {
            // O Windows aceita 1 por dia e pode estar desligado: se falhar, o backup proprio ainda garante o desfazer.
            try
            {
                using (var c = new ManagementClass(@"\\.\root\default", "SystemRestore", null))
                    c.InvokeMethod("CreateRestorePoint", new object[] { "Antes do Pulso", 12, 100 });
            }
            catch { }
        }

        public static bool Otimizado() { return !Load().Vazio; }

        public static Dictionary<string, bool> Status()
        {
            var b = Load();
            var d = new Dictionary<string, bool>();
            foreach (var t in Tweaks)
            {
                var ok = t.Regs().All(r => { var cur = Read(r.Hive, r.Key, r.Name); return cur != null && Convert.ToString(cur, Inv) == Convert.ToString(r.Value, Inv); });
                d[t.Id] = ok && (!t.Energia || PowerAtivo(b));
            }
            return d;
        }

        public static void Apply(ICollection<string> ids, Action<string> progresso)
        {
            var b = Load();
            if (b.Vazio) { progresso("Criando ponto de restauração do Windows…"); PontoRestauracao(); }
            foreach (var t in Tweaks.Where(x => ids.Contains(x.Id)))
            {
                progresso(t.Nome + "…");
                if (t.Energia) SetPower(b);
                foreach (var r in t.Regs()) Set(b, r);
                Save(b); // a cada item, para nunca perder um original se algo falhar no meio
            }
        }

        public static void Undo()
        {
            var b = Load();
            if (b.Vazio) return;
            RestoreRegs(b);
            if (b.PowerOld != null) Run("powercfg", "-setactive " + b.PowerOld);
            if (b.PowerNew != null) Run("powercfg", "-delete " + b.PowerNew);
            File.Delete(BackupFile);
        }

        public static Hardware Info()
        {
            var h = new Hardware();
            try { h.Cpu = Regex.Replace(((Read(LM, @"HARDWARE\DESCRIPTION\System\CentralProcessor\0", "ProcessorNameString") as string) ?? "—"), @"\s+", " ").Trim(); } catch { }
            try
            {
                using (var s = new ManagementObjectSearcher("SELECT Name FROM Win32_VideoController"))
                    h.Gpu = string.Join(" + ", s.Get().Cast<ManagementObject>().Select(o => (string)o["Name"]).Where(n => n != null).Distinct());
                using (var s = new ManagementObjectSearcher("SELECT TotalPhysicalMemory FROM Win32_ComputerSystem"))
                    h.Ram = Math.Round(Convert.ToDouble(s.Get().Cast<ManagementObject>().First()["TotalPhysicalMemory"]) / (1024.0 * 1024 * 1024)) + " GB";
                using (var s = new ManagementObjectSearcher("SELECT Name FROM Win32_Battery"))
                    h.Notebook = s.Get().Count > 0;
            }
            catch { }
            try
            {
                const string nt = @"SOFTWARE\Microsoft\Windows NT\CurrentVersion";
                int build; int.TryParse(Read(LM, nt, "CurrentBuild") as string, out build);
                h.Windows = (build >= 22000 ? "Windows 11 " : "Windows 10 ") + (Read(LM, nt, "DisplayVersion") as string ?? "");
            }
            catch { }
            return h;
        }

        // Autoteste do backup/restauracao numa chave de teste (nao mexe no sistema). Chamado de fora pelo script de build.
        public static string SelfTest()
        {
            var real = BackupFile;
            BackupFile = Path.Combine(Path.GetTempPath(), "pulso-teste.txt");
            const string k = @"Software\PulsoTeste";
            try
            {
                using (var root = Root(CU)) using (var key = root.CreateSubKey(k))
                { key.SetValue("A", 5, RegistryValueKind.DWord); key.SetValue("M", new[] { "x", "y" }, RegistryValueKind.MultiString); }
                var b = new Backup();
                Set(b, D(CU, k, "A", 1)); Set(b, S(CU, k, "B", "novo")); Set(b, D(CU, k, "A", 2)); Set(b, D(CU, k, "C", -1));
                Set(b, S(CU, k, "M", "z"));
                Save(b);
                RestoreRegs(Load());
                if (!(Read(CU, k, "A") is int) || (int)Read(CU, k, "A") != 5) throw new Exception("A não voltou para 5");
                if (Read(CU, k, "B") != null || Read(CU, k, "C") != null) throw new Exception("valor novo não foi apagado");
                var m = Read(CU, k, "M") as string[];
                if (m == null || string.Join(",", m) != "x,y") throw new Exception("MultiString não voltou");
                if (Tweaks.Any(t => t.Regs().Count == 0)) throw new Exception("ajuste sem valores");
                return "OK";
            }
            finally
            {
                using (var root = Root(CU)) root.DeleteSubKeyTree(k, false);
                if (File.Exists(BackupFile)) File.Delete(BackupFile);
                BackupFile = real;
            }
        }
    }
}
