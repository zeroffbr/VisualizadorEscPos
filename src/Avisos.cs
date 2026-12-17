using System;
using System.Diagnostics;
using System.Media;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace VisualizadorEscPos
{
    // Avisa de impressão nova numa aba Rede quando a janela está minimizada ou atrás de outro programa.
    class Avisos : IDisposable
    {
        readonly Form janela;
        NotifyIcon icone;
        AbaRede abaPendente;
        Trabalho trabalhoPendente;
        int pendentes;
        FormWindowState estadoAntes = FormWindowState.Normal;

        public event Action<AbaRede, Trabalho> Abrir;

        public Avisos(Form janela)
        {
            this.janela = janela;
            janela.Activated += delegate { Limpar(); };
            janela.Resize += delegate
            {
                if (janela.WindowState != FormWindowState.Minimized)
                    estadoAntes = janela.WindowState;
            };
        }

        public bool Balao
        {
            get { return Config.Logico("avisoBalao", true); }
            set { Config.Gravar("avisoBalao", value); if (!value) EsconderIcone(); }
        }

        public bool Piscar
        {
            get { return Config.Logico("avisoPiscar", true); }
            set { Config.Gravar("avisoPiscar", value); }
        }

        public bool Bipe
        {
            get { return Config.Logico("avisoBipe", false); }
            set { Config.Gravar("avisoBipe", value); }
        }

        public int Pendentes { get { return pendentes; } }

        public void Chegou(AbaRede aba, Trabalho t)
        {
            if (EmFoco())
                return;
            pendentes++;
            abaPendente = aba;
            trabalhoPendente = t;
            if (Balao)
                MostrarBalao(aba, t);
            if (Piscar)
                PiscarBarra();
            if (Bipe)
                SystemSounds.Exclamation.Play();
        }

        // Em foco é quando a janela (ou uma caixa de diálogo dela) está na frente e não minimizada.
        public bool EmFoco()
        {
            if (!janela.Visible || janela.WindowState == FormWindowState.Minimized)
                return false;
            try
            {
                IntPtr frente = GetForegroundWindow();
                uint processo;
                GetWindowThreadProcessId(frente, out processo);
                return frente != IntPtr.Zero && processo == (uint)Process.GetCurrentProcess().Id;
            }
            catch (DllNotFoundException) { }
            catch (EntryPointNotFoundException) { }
            return Form.ActiveForm != null;
        }

        void MostrarBalao(AbaRede aba, Trabalho t)
        {
            if (icone == null)
            {
                icone = new NotifyIcon();
                icone.Icon = janela.Icon;
                icone.Text = "Visualizador ESC/POS";
                icone.BalloonTipClicked += delegate { Mostrar(); };
                icone.MouseClick += delegate(object s, MouseEventArgs e)
                {
                    if (e.Button == MouseButtons.Left)
                        Mostrar();
                };
            }
            string detalhe = "#" + t.Numero + " de " + t.Origem + " às " + t.Hora.ToString("HH:mm:ss")
                + ", " + t.Dados.Length + " bytes. Clique para ver.";
            string titulo = pendentes == 1 ? "Nova impressão em " + aba.Nome : pendentes + " impressões novas";
            string texto = pendentes == 1 ? detalhe : "A última foi em " + aba.Nome + ": " + detalhe;
            icone.Visible = true;
            icone.ShowBalloonTip(5000, Cortar(titulo, 63), Cortar(texto, 255), ToolTipIcon.Info);
        }

        static string Cortar(string texto, int maximo)
        {
            return texto.Length <= maximo ? texto : texto.Substring(0, maximo - 3) + "...";
        }

        // Traz a janela de volta como estava antes de minimizar e mostra a última impressão avisada.
        public void Mostrar()
        {
            AbaRede aba = abaPendente;
            Trabalho t = trabalhoPendente;
            if (janela.WindowState == FormWindowState.Minimized)
                janela.WindowState = estadoAntes;
            janela.Show();
            janela.Activate();
            if (aba != null && !aba.IsDisposed && Abrir != null)
                Abrir(aba, t);
            Limpar();
        }

        void Limpar()
        {
            pendentes = 0;
            abaPendente = null;
            trabalhoPendente = null;
            EsconderIcone();
        }

        void EsconderIcone()
        {
            if (icone != null)
                icone.Visible = false;
        }

        // Pisca o botão na barra de tarefas até a janela voltar para a frente.
        void PiscarBarra()
        {
            if (!janela.IsHandleCreated)
                return;
            try
            {
                FLASHWINFO info = new FLASHWINFO();
                info.cbSize = (uint)Marshal.SizeOf(typeof(FLASHWINFO));
                info.hwnd = janela.Handle;
                info.dwFlags = FLASHW_TRAY | FLASHW_TIMERNOFG;
                FlashWindowEx(ref info);
            }
            catch (DllNotFoundException) { }
            catch (EntryPointNotFoundException) { }
        }

        public void Dispose()
        {
            if (icone != null)
            {
                icone.Visible = false;
                icone.Dispose();
                icone = null;
            }
        }

        const uint FLASHW_TRAY = 2;
        const uint FLASHW_TIMERNOFG = 12;

        [StructLayout(LayoutKind.Sequential)]
        struct FLASHWINFO
        {
            public uint cbSize;
            public IntPtr hwnd;
            public uint dwFlags;
            public uint uCount;
            public uint dwTimeout;
        }

        [DllImport("user32.dll")]
        static extern bool FlashWindowEx(ref FLASHWINFO pwfi);

        [DllImport("user32.dll")]
        static extern IntPtr GetForegroundWindow();

        [DllImport("user32.dll")]
        static extern uint GetWindowThreadProcessId(IntPtr hWnd, out uint lpdwProcessId);
    }
}
