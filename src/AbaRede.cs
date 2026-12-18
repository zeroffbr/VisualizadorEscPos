using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Net.Sockets;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace VisualizadorEscPos
{
    class AbaRede : Aba
    {
        const int PortaInicial = 9100;
        static readonly int[] ColunasValidas = { 48, 42, 40, 32 };
        static readonly List<AbaRede> abertas = new List<AbaRede>();

        readonly int id;
        readonly bool formatoGuardado;
        bool carregando = true;
        readonly ServidorRede servidor = new ServidorRede();
        readonly Historico historico;
        int limpezas;
        readonly List<Trabalho> trabalhos = new List<Trabalho>();
        readonly Panel cabecalho = new Panel();
        readonly Label rotuloEstado = new Label();
        readonly Label rotuloNome = new Label();
        readonly TextBox campoNome = new TextBox();
        readonly Label rotuloPorta = new Label();
        readonly NumericUpDown campoPorta = new NumericUpDown();
        readonly CheckBox checkRede = new CheckBox();
        readonly Button botaoLigar = new Button();
        readonly Label rotuloDica = new Label();
        readonly Button botaoCopiar = new Button();
        readonly Panel barraDica = new Panel();
        readonly Label rotuloRepassar = new Label();
        readonly ComboBox comboRepassar = new ComboBox();
        readonly TextBox campoEndereco = new TextBox();
        readonly Label rotuloRepasse = new Label();
        readonly Repassador repassador = new Repassador();
        bool preenchendoRepasse;
        readonly Panel colunaLista = new Panel();
        readonly Panel barraBusca = new Panel();
        readonly TextBox campoBusca = new TextBox();
        readonly Label rotuloBusca = new Label();
        readonly Timer atrasoBusca = new Timer();
        readonly Timer marcarSinais = new Timer();
        string termoBusca = "";
        bool montandoLista;
        readonly ListView lista = new ListView();
        readonly Splitter divisor = new Splitter();
        readonly ToolTip dicas = new ToolTip();
        string erro;

        public event Action<AbaRede, Trabalho> ImpressaoRecebida;

        public AbaRede(int id)
        {
            this.id = id;
            abertas.Add(this);
            historico = new Historico(id);
            historico.Falhou += delegate(string m) { NaTela(delegate { DefinirSituacao("Não foi possível guardar o histórico de " + Nome + ": " + m); }); };
            servidor.ContinuarDe(historico.MaiorNumero());

            cabecalho.Dock = DockStyle.Top;
            cabecalho.Height = 52;
            cabecalho.BackColor = Tema.Superficie;
            cabecalho.Padding = new Padding(14, 0, 14, 0);
            cabecalho.Paint += delegate(object s, PaintEventArgs e)
            {
                using (Pen caneta = new Pen(Tema.Borda))
                    e.Graphics.DrawLine(caneta, 0, cabecalho.Height - 1, cabecalho.Width, cabecalho.Height - 1);
                Color cor = servidor.Ativo ? Tema.Verde : erro != null ? Tema.Vermelho : Tema.TextoSuave;
                e.Graphics.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
                using (SolidBrush ponto = new SolidBrush(cor))
                    e.Graphics.FillEllipse(ponto, 16, cabecalho.Height / 2 - 5, 10, 10);
            };

            rotuloEstado.AutoSize = false;
            rotuloEstado.SetBounds(32, 8, 230, 36);
            rotuloEstado.TextAlign = ContentAlignment.MiddleLeft;
            rotuloEstado.Font = Tema.FonteForte;
            rotuloEstado.ForeColor = Tema.Texto;

            rotuloNome.Text = "Nome";
            rotuloNome.AutoSize = true;
            rotuloNome.ForeColor = Tema.TextoSuave;
            rotuloNome.Location = new Point(270, 17);

            campoNome.Width = 160;
            campoNome.Location = new Point(310, 14);
            campoNome.BorderStyle = BorderStyle.FixedSingle;
            campoNome.MaxLength = 40;
            campoNome.Text = Config.Texto(Chave("nome"), NomePadrao(id));
            dicas.SetToolTip(campoNome, "Nome da aba, por exemplo o nome da impressora no Lógica (CAIXA, BAR, COZINHA...)");
            campoNome.TextChanged += delegate
            {
                Config.Gravar(Chave("nome"), campoNome.Text.Trim());
                AvisarTituloMudou();
            };

            rotuloPorta.Text = "Porta";
            rotuloPorta.AutoSize = true;
            rotuloPorta.ForeColor = Tema.TextoSuave;
            rotuloPorta.Location = new Point(484, 17);

            campoPorta.Minimum = 1;
            campoPorta.Maximum = 65535;
            campoPorta.Value = Math.Max(1, Math.Min(65535, Config.Inteiro(Chave("porta"), PortaLivre())));
            campoPorta.Width = 70;
            campoPorta.Location = new Point(524, 14);
            campoPorta.BorderStyle = BorderStyle.FixedSingle;
            campoPorta.ValueChanged += delegate
            {
                Config.Gravar(Chave("porta"), (int)campoPorta.Value);
                AtualizarCabecalho();
                if (!carregando)
                    RevalidarRepasses();
            };

            checkRede.Text = "Aceitar de outros computadores";
            checkRede.AutoSize = true;
            checkRede.ForeColor = Tema.Texto;
            checkRede.Location = new Point(608, 16);
            checkRede.Checked = Config.Logico(Chave("aceitarRede"), false);
            checkRede.CheckedChanged += delegate { Config.Gravar(Chave("aceitarRede"), checkRede.Checked); };
            dicas.SetToolTip(checkRede, "Desmarcado, só aceita impressões deste computador (127.0.0.1). Marcado, o Windows pode pedir liberação no firewall.");

            botaoLigar.FlatStyle = FlatStyle.Flat;
            botaoLigar.FlatAppearance.BorderSize = 0;
            botaoLigar.Font = Tema.FonteForte;
            botaoLigar.Size = new Size(96, 30);
            botaoLigar.Location = new Point(834, 11);
            botaoLigar.Cursor = Cursors.Hand;
            botaoLigar.Click += delegate { if (servidor.Ativo) Desligar(); else Ligar(); };

            cabecalho.Controls.Add(rotuloEstado);
            cabecalho.Controls.Add(rotuloNome);
            cabecalho.Controls.Add(campoNome);
            cabecalho.Controls.Add(rotuloPorta);
            cabecalho.Controls.Add(campoPorta);
            cabecalho.Controls.Add(checkRede);
            cabecalho.Controls.Add(botaoLigar);
            campoNome.BringToFront();
            campoPorta.BringToFront();
            cabecalho.Layout += delegate
            {
                rotuloNome.Left = campoNome.Left - rotuloNome.Width - 4;
                rotuloPorta.Left = campoPorta.Left - rotuloPorta.Width - 4;
            };

            barraDica.Dock = DockStyle.Top;
            barraDica.Height = 40;
            barraDica.BackColor = Tema.AcentoClaro;
            rotuloDica.AutoSize = true;
            rotuloDica.Font = new Font("Consolas", 11f, FontStyle.Bold);
            rotuloDica.ForeColor = Tema.Acento;
            botaoCopiar.Text = "Copiar";
            botaoCopiar.FlatStyle = FlatStyle.Flat;
            botaoCopiar.FlatAppearance.BorderColor = Tema.Acento;
            botaoCopiar.ForeColor = Tema.Acento;
            botaoCopiar.BackColor = Tema.Superficie;
            botaoCopiar.AutoSize = true;
            botaoCopiar.AutoSizeMode = AutoSizeMode.GrowAndShrink;
            botaoCopiar.Padding = new Padding(8, 2, 8, 2);
            botaoCopiar.Cursor = Cursors.Hand;
            botaoCopiar.Click += delegate
            {
                try { Clipboard.SetText(PortaAcbr); DefinirSituacao("Copiado: " + PortaAcbr); }
                catch (Exception) { }
            };

            rotuloRepassar.Text = "Repassar para";
            rotuloRepassar.AutoSize = true;
            rotuloRepassar.ForeColor = Tema.Acento;
            comboRepassar.DropDownStyle = ComboBoxStyle.DropDownList;
            comboRepassar.FlatStyle = FlatStyle.Flat;
            comboRepassar.Width = 230;
            comboRepassar.DropDown += delegate { PreencherRepasse(); };
            comboRepassar.SelectedIndexChanged += delegate { RepasseMudou(true); };
            dicas.SetToolTip(comboRepassar, "Manda cada impressão recebida também para uma impressora de verdade, para conferir a tela e o papel juntos");
            campoEndereco.Width = 150;
            campoEndereco.MaxLength = 100;
            campoEndereco.BorderStyle = BorderStyle.FixedSingle;
            campoEndereco.TextChanged += delegate { RepasseMudou(false); };
            dicas.SetToolTip(campoEndereco, "IP:porta da impressora de rede, por exemplo 192.168.0.50:9100 (sem porta, usa 9100)");
            rotuloRepasse.AutoSize = false;
            rotuloRepasse.AutoEllipsis = true;
            rotuloRepasse.TextAlign = ContentAlignment.MiddleLeft;
            rotuloRepasse.Height = 20;

            barraDica.Layout += delegate
            {
                int meio = barraDica.Height / 2;
                rotuloDica.Location = new Point(16, meio - rotuloDica.Height / 2);
                botaoCopiar.Location = new Point(rotuloDica.Right + 12, meio - botaoCopiar.Height / 2);
                int direita = barraDica.Width - 16;
                if (campoEndereco.Visible)
                {
                    campoEndereco.Location = new Point(direita - campoEndereco.Width, meio - campoEndereco.Height / 2);
                    direita = campoEndereco.Left - 6;
                }
                comboRepassar.Location = new Point(direita - comboRepassar.Width, meio - comboRepassar.Height / 2);
                rotuloRepassar.Location = new Point(comboRepassar.Left - rotuloRepassar.Width - 6, meio - rotuloRepassar.Height / 2);
                int inicio = botaoCopiar.Right + 20;
                rotuloRepasse.SetBounds(inicio, meio - rotuloRepasse.Height / 2, Math.Max(0, rotuloRepassar.Left - 16 - inicio), rotuloRepasse.Height);
            };
            barraDica.Controls.Add(rotuloDica);
            barraDica.Controls.Add(botaoCopiar);
            barraDica.Controls.Add(rotuloRepasse);
            barraDica.Controls.Add(rotuloRepassar);
            barraDica.Controls.Add(comboRepassar);
            barraDica.Controls.Add(campoEndereco);

            barraBusca.Dock = DockStyle.Top;
            barraBusca.Height = 38;
            barraBusca.BackColor = Tema.Superficie;
            barraBusca.Paint += delegate(object s, PaintEventArgs e)
            {
                using (Pen caneta = new Pen(Tema.Borda))
                    e.Graphics.DrawLine(caneta, 0, barraBusca.Height - 1, barraBusca.Width, barraBusca.Height - 1);
            };
            campoBusca.BorderStyle = BorderStyle.FixedSingle;
            campoBusca.MaxLength = 100;
            campoBusca.HandleCreated += delegate
            {
                // Texto cinza dentro do campo vazio (EM_SETCUEBANNER), mesmo com o cursor nele.
                SendMessage(campoBusca.Handle, 0x1501, (IntPtr)1, "Buscar nas impressões (Ctrl+F)");
            };
            dicas.SetToolTip(campoBusca, "Mostra só as impressões que têm este texto, por exemplo o número do pedido ou o nome do cliente.\n"
                + "Não diferencia maiúsculas nem acentos. Enter vai para a lista, Esc limpa a busca.");
            campoBusca.TextChanged += delegate
            {
                atrasoBusca.Stop();
                atrasoBusca.Start();
            };
            campoBusca.KeyDown += delegate(object s, KeyEventArgs e)
            {
                if (e.KeyCode == Keys.Escape)
                {
                    if (campoBusca.Text.Length > 0)
                        LimparBusca();
                    else
                        lista.Focus();
                    e.Handled = e.SuppressKeyPress = true;
                }
                else if (e.KeyCode == Keys.Enter || e.KeyCode == Keys.Down)
                {
                    atrasoBusca.Stop();
                    AplicarBusca();
                    lista.Focus();
                    if (lista.SelectedItems.Count == 0 && lista.Items.Count > 0)
                    {
                        lista.Items[0].Selected = true;
                        lista.Items[0].Focused = true;
                    }
                    e.Handled = e.SuppressKeyPress = true;
                }
            };
            // A coluna Sinais das impressões carregadas do disco é preenchida aos poucos,
            // para a lista aparecer na hora mesmo com muitas impressões guardadas.
            marcarSinais.Interval = 30;
            marcarSinais.Tick += delegate { MarcarSinaisPendentes(); };
            atrasoBusca.Interval = 250;
            atrasoBusca.Tick += delegate
            {
                atrasoBusca.Stop();
                AplicarBusca();
            };
            rotuloBusca.AutoSize = true;
            rotuloBusca.ForeColor = Tema.TextoSuave;
            dicas.SetToolTip(rotuloBusca, "Impressões que têm o texto buscado, de todas as desta aba");
            barraBusca.Layout += delegate
            {
                int meio = barraBusca.Height / 2;
                int direita = barraBusca.Width - 10;
                rotuloBusca.Location = new Point(direita - rotuloBusca.Width, meio - rotuloBusca.Height / 2);
                if (rotuloBusca.Text.Length > 0)
                    direita = rotuloBusca.Left - 8;
                campoBusca.SetBounds(10, meio - campoBusca.Height / 2, Math.Max(40, direita - 10), campoBusca.Height);
            };
            barraBusca.Controls.Add(campoBusca);
            barraBusca.Controls.Add(rotuloBusca);

            colunaLista.Dock = DockStyle.Left;
            colunaLista.Width = 456;
            colunaLista.BackColor = Tema.Superficie;

            lista.Dock = DockStyle.Fill;
            lista.View = View.Details;
            lista.FullRowSelect = true;
            lista.HideSelection = false;
            lista.MultiSelect = true;
            lista.BorderStyle = BorderStyle.None;
            lista.Columns.Add("#", 44);
            lista.Columns.Add("Hora", 90);
            lista.Columns.Add("Bytes", 64, HorizontalAlignment.Right);
            lista.Columns.Add("Origem", 84);
            lista.Columns.Add("Repasse", 76);
            lista.Columns.Add("Sinais", 80);
            lista.ShowItemToolTips = true;
            lista.SelectedIndexChanged += delegate { if (!montandoLista) Carregar(); };

            ContextMenuStrip menu = new ContextMenuStrip();
            menu.Renderer = new RenderizadorModerno();
            ToolStripItem itemComparar = menu.Items.Add("Comparar com a anterior", null, delegate { CompararSelecionadas(); });
            menu.Items.Add(new ToolStripSeparator());
            ToolStripItem itemSalvar = menu.Items.Add("Salvar como .prn...", null, delegate { SalvarTrabalho(); });
            ToolStripItem itemRepassar = menu.Items.Add("Repassar de novo", null, delegate { RepassarSelecionado(); });
            ToolStripItem itemApagar = menu.Items.Add("Apagar", null, delegate { ApagarSelecionado(); });
            menu.Items.Add(new ToolStripSeparator());
            menu.Opening += delegate
            {
                int n = lista.SelectedItems.Count;
                itemComparar.Text = n == 2 ? "Comparar as duas selecionadas" : "Comparar com a anterior";
                itemComparar.Enabled = n == 2 || (n == 1 && Anterior((Trabalho)lista.SelectedItems[0].Tag) != null);
                itemComparar.ToolTipText = "Para comparar duas quaisquer, selecione as duas com Ctrl + clique";
                itemSalvar.Enabled = n == 1;
                itemRepassar.Enabled = n == 1;
                itemApagar.Enabled = n > 0;
                itemApagar.Text = n > 1 ? "Apagar as " + n : "Apagar";
            };
            menu.Items.Add("Limpar histórico", null, delegate { LimparTudo(); });
            menu.Items.Add(MenuHistorico());
            lista.ContextMenuStrip = menu;
            lista.KeyDown += delegate(object s, KeyEventArgs e) { if (e.KeyCode == Keys.Delete) ApagarSelecionado(); };

            divisor.Dock = DockStyle.Left;
            divisor.Width = 4;
            divisor.BackColor = Tema.Borda;

            colunaLista.Controls.Add(lista);
            colunaLista.Controls.Add(barraBusca);

            Controls.Add(Visao);
            Controls.Add(divisor);
            Controls.Add(colunaLista);
            Controls.Add(barraDica);
            Controls.Add(cabecalho);

            servidor.TrabalhoRecebido += delegate(Trabalho t) { NaTela(delegate { Receber(t); }); };
            servidor.Erro += delegate(string m) { NaTela(delegate { DefinirSituacao("Erro em " + Nome + ": " + m); }); };
            servidor.LerModelo = delegate { return Modelo; };
            servidor.PedidoEnq += delegate(string m) { NaTela(delegate { DefinirSituacao(Nome + ": " + m); }); };

            int colunasGuardadas = Config.Inteiro(Chave("colunas"), 0);
            Modelo modeloGuardado;
            if (Array.IndexOf(ColunasValidas, colunasGuardadas) >= 0
                && Enum.TryParse(Config.Texto(Chave("modelo"), ""), out modeloGuardado)
                && Enum.IsDefined(typeof(Modelo), modeloGuardado))
            {
                Colunas = colunasGuardadas;
                Modelo = modeloGuardado;
                formatoGuardado = true;
            }

            Config.Gravar(Chave("nome"), campoNome.Text.Trim());
            Config.Gravar(Chave("porta"), (int)campoPorta.Value);
            Config.Gravar(Chave("aceitarRede"), checkRede.Checked);
            string repassar = Config.Texto(Chave("repassar"), "");
            if (repassar.StartsWith("tcp:"))
                campoEndereco.Text = repassar.Substring(4);
            Destino guardado = Destino.Ler(repassar);
            PreencherRepasse(guardado != null && guardado.Impressora ? guardado.Nome : null, repassar.StartsWith("tcp:"));
            carregando = false;
            RepasseMudou(false);

            AtualizarCabecalho();
            CarregarHistorico();
        }

        [DllImport("user32.dll", CharSet = CharSet.Unicode)]
        static extern IntPtr SendMessage(IntPtr hWnd, int msg, IntPtr wParam, string lParam);

        public int Id { get { return id; } }
        public string Nome
        {
            get
            {
                string nome = campoNome.Text.Trim();
                return nome.Length > 0 ? nome : NomePadrao(id);
            }
        }
        public bool TemFormatoGuardado { get { return formatoGuardado; } }

        public override string Titulo { get { return Nome; } }
        public override string Dica { get { return Nome + ": recebe impressões pela rede (TCP) na porta " + campoPorta.Value; } }
        public override char Glifo { get { return ''; } }
        public override string NomeSugerido { get { return NomeArquivo(Nome); } }

        string PortaAcbr { get { return "TCP:127.0.0.1:" + campoPorta.Value; } }

        public bool Ativo { get { return servidor.Ativo; } }

        string Chave(string nome)
        {
            return "rede" + id + "." + nome;
        }

        static string NomePadrao(int id)
        {
            return id == 1 ? "Impressora de rede" : "Impressora de rede " + id;
        }

        static string NomeArquivo(string nome)
        {
            foreach (char c in Path.GetInvalidFileNameChars())
                nome = nome.Replace(c, '-');
            return nome;
        }

        public static bool Existe(int id)
        {
            foreach (AbaRede a in abertas)
                if (a.id == id)
                    return true;
            return false;
        }

        public static int ProximoId()
        {
            int id = 1;
            while (Existe(id))
                id++;
            return id;
        }

        int PortaLivre()
        {
            int porta = PortaInicial;
            bool usada = true;
            while (usada && porta < 65535)
            {
                usada = false;
                foreach (AbaRede a in abertas)
                    if (a != this && (a.campoPorta.Value == porta || (a.servidor.Ativo && a.servidor.Porta == porta)))
                        usada = true;
                if (usada)
                    porta++;
            }
            return porta;
        }

        AbaRede UsandoPorta(int porta)
        {
            foreach (AbaRede a in abertas)
                if (a != this && a.servidor.Ativo && a.servidor.Porta == porta)
                    return a;
            return null;
        }

        protected override void FormatoMudou()
        {
            if (carregando)
                return;
            Config.Gravar(Chave("colunas"), Colunas);
            Config.Gravar(Chave("modelo"), Modelo.ToString());
            // O texto de cada impressão pode mudar com a página de código ou a quebra de linha.
            if (termoBusca.Length > 0)
                MontarLista();
            else
                RefazerSinais();
        }

        public void Esquecer()
        {
            historico.ApagarPasta();
            foreach (string nome in new string[] { "nome", "porta", "aceitarRede", "ligada", "colunas", "modelo", "repassar" })
                Config.Remover(Chave(nome));
        }

        public static void MigrarConfigAntiga()
        {
            if (Config.Texto("redes", null) != null)
                return;
            bool ligada = Config.Logico("redeLigada", false);
            if (Config.Texto("porta", null) != null)
                Config.Gravar("rede1.porta", Config.Inteiro("porta", PortaInicial));
            if (Config.Texto("aceitarRede", null) != null)
                Config.Gravar("rede1.aceitarRede", Config.Logico("aceitarRede", false));
            Config.Gravar("rede1.ligada", ligada);
            Config.Gravar("redes", ligada ? "1" : "");
            Config.Remover("porta");
            Config.Remover("aceitarRede");
            Config.Remover("redeLigada");
        }

        void NaTela(MethodInvoker acao)
        {
            if (IsDisposed)
                return;
            try { BeginInvoke(acao); }
            catch (InvalidOperationException) { }
        }

        public void Ligar()
        {
            int porta = (int)campoPorta.Value;
            AbaRede outra = UsandoPorta(porta);
            if (outra != null)
            {
                erro = "A porta " + porta + " já está em uso pela aba " + outra.Nome;
                DefinirSituacao("Não foi possível ligar " + Nome + ": " + erro);
                AtualizarCabecalho();
                return;
            }
            try
            {
                servidor.Iniciar(porta, checkRede.Checked);
                erro = null;
                Config.Gravar(Chave("ligada"), true);
                DefinirSituacao(Nome + " ligada na porta " + porta);
            }
            catch (SocketException ex)
            {
                erro = ex.SocketErrorCode == SocketError.AddressAlreadyInUse
                    ? "A porta " + porta + " já está em uso por outro programa"
                    : ex.Message;
                DefinirSituacao("Não foi possível ligar " + Nome + ": " + erro);
            }
            AtualizarCabecalho();
        }

        public void Desligar()
        {
            servidor.Parar();
            Config.Gravar(Chave("ligada"), false);
            DefinirSituacao(Nome + " desligada");
            AtualizarCabecalho();
        }

        void AtualizarCabecalho()
        {
            bool ligado = servidor.Ativo;
            rotuloEstado.Text = ligado
                ? "Recebendo em " + (servidor.AceitaRede ? "todas as redes" : "127.0.0.1") + ":" + servidor.Porta
                : erro ?? "Desligada";
            rotuloEstado.ForeColor = !ligado && erro != null ? Tema.Vermelho : Tema.Texto;
            // Travados enquanto ligada, sem Enabled = false: desabilitado, o Windows
            // pinta o texto num cinza fixo que some no tema escuro.
            campoPorta.ReadOnly = ligado;
            campoPorta.Increment = ligado ? 0 : 1;
            campoPorta.TabStop = !ligado;
            campoPorta.ForeColor = ligado ? Tema.TextoDesligado : Tema.Texto;
            checkRede.AutoCheck = !ligado;
            checkRede.TabStop = !ligado;
            checkRede.ForeColor = ligado ? Tema.TextoDesligado : Tema.Texto;
            botaoLigar.Text = ligado ? "Desligar" : "Ligar";
            botaoLigar.BackColor = ligado ? Tema.Realce : Tema.Acento;
            botaoLigar.ForeColor = ligado ? Tema.Texto : Tema.TextoNoAcento;
            rotuloDica.Text = PortaAcbr;
            dicas.SetToolTip(rotuloDica, "Porta que deve ser usada na impressora do Lógica");
            if (rotuloDica.Parent != null) rotuloDica.Parent.PerformLayout();
            cabecalho.Invalidate();
        }

        void Receber(Trabalho t)
        {
            trabalhos.Add(t);
            Sinais.De(t, Modelo);
            // Com uma busca ativa, a impressão nova só entra na lista se tiver o texto buscado.
            bool aparece = Bate(t);
            ListViewItem item = null;
            if (aparece)
            {
                item = NovoItem(t);
                lista.Items.Insert(0, item);
            }
            historico.Gravar(t);
            Podar();
            if (item != null && item.ListView != null)
            {
                lista.SelectedItems.Clear();
                item.Selected = true;
                item.Focused = true;
            }
            Novidade = true;
            DefinirSituacao("Impressão #" + t.Numero + " recebida de " + t.Origem + " às " + t.Hora.ToString("HH:mm:ss")
                + "  —  " + t.Dados.Length + " bytes" + Sinais.Situacao(t.AbreGaveta, t.Bipa)
                + "  —  " + trabalhos.Count + " no histórico"
                + (aparece ? "" : "  —  fora da lista porque não tem o texto buscado"));
            Repassar(t, false);
            if (ImpressaoRecebida != null)
                ImpressaoRecebida(this, t);
        }

        ListViewItem NovoItem(Trabalho t)
        {
            ListViewItem item = new ListViewItem(t.Numero.ToString());
            item.SubItems.Add(t.Hora.Date == DateTime.Today ? t.Hora.ToString("HH:mm:ss") : t.Hora.ToString("dd/MM HH:mm"));
            item.SubItems.Add(t.Dados.Length.ToString());
            item.SubItems.Add(t.Origem);
            item.SubItems.Add(t.Repasse ?? "");
            item.SubItems.Add("");
            item.Tag = t;
            if (t.FalhaRepasse != null)
                item.ForeColor = Tema.Vermelho;
            if (t.SinaisLidos && t.SinaisModelo == Modelo)
                MostrarSinais(item);
            else
            {
                item.ToolTipText = DicaDaLinha(t);
                marcarSinais.Start();
            }
            return item;
        }

        // Dica da linha da lista: falha do repasse e se abre a gaveta ou bipa.
        string DicaDaLinha(Trabalho t)
        {
            string sinais = t.SinaisLidos && t.SinaisModelo == Modelo ? InterpretadorEscPos.DescreverSinais(t.AbreGaveta, t.Bipa) : "";
            if (sinais.Length > 0)
                sinais = char.ToUpper(sinais[0]) + sinais.Substring(1);
            if (t.FalhaRepasse == null)
                return sinais;
            return "Repasse: " + t.FalhaRepasse + (sinais.Length > 0 ? "\n" + sinais : "");
        }

        void MostrarSinais(ListViewItem item)
        {
            Trabalho t = (Trabalho)item.Tag;
            string texto = t.SinaisLidos && t.SinaisModelo == Modelo ? Sinais.Coluna(t) : "";
            if (item.SubItems[5].Text != texto)
                item.SubItems[5].Text = texto;
            item.ToolTipText = DicaDaLinha(t);
        }

        // Calcula os sinais de algumas impressões por vez, sem travar a tela.
        void MarcarSinaisPendentes()
        {
            int feitos = 0;
            foreach (ListViewItem item in lista.Items)
            {
                Trabalho t = (Trabalho)item.Tag;
                if (t.SinaisLidos && t.SinaisModelo == Modelo)
                    continue;
                if (feitos == 15)
                    return;
                Sinais.De(t, Modelo);
                MostrarSinais(item);
                feitos++;
            }
            marcarSinais.Stop();
        }

        // O modelo da aba mudou: as marcas podem mudar (ESC v e ESC p não são iguais em todo modelo).
        void RefazerSinais()
        {
            foreach (ListViewItem item in lista.Items)
                MostrarSinais(item);
            marcarSinais.Start();
        }

        ListViewItem ItemDe(Trabalho t)
        {
            foreach (ListViewItem item in lista.Items)
                if (item.Tag == t)
                    return item;
            return null;
        }

        // Traz de volta as impressões guardadas da última vez. A leitura roda em segundo plano;
        // o que chegar pela rede enquanto isso fica em cima, como mais novo.
        void CarregarHistorico()
        {
            if (!Historico.Ligado)
                return;
            int limpezasAntes = limpezas;
            // A aba nasce antes da janela aparecer e pode ainda não ter handle para o BeginInvoke;
            // o contexto da thread da tela entrega assim que o programa estiver rodando.
            System.Threading.SynchronizationContext tela = System.Threading.SynchronizationContext.Current;
            historico.Ler(delegate(List<Trabalho> lidos)
            {
                System.Threading.SendOrPostCallback mostrar = delegate
                {
                    if (IsDisposed || limpezas != limpezasAntes || lidos.Count == 0)
                        return;
                    trabalhos.InsertRange(0, lidos);
                    if (termoBusca.Length > 0)
                    {
                        Podar();
                        MontarLista();
                        return;
                    }
                    lista.BeginUpdate();
                    for (int i = lidos.Count - 1; i >= 0; i--)
                        lista.Items.Add(NovoItem(lidos[i]));
                    lista.EndUpdate();
                    Podar();
                    if (lista.SelectedItems.Count == 0 && lista.Items.Count > 0)
                    {
                        lista.Items[0].Selected = true;
                        lista.Items[0].Focused = true;
                    }
                };
                if (tela != null)
                    tela.Post(mostrar, null);
                else
                    NaTela(delegate { mostrar(null); });
            });
        }

        // Tira da lista e do disco o que passou do limite de quantidade ou de dias.
        void Podar()
        {
            int maximo = Historico.Maximo;
            DateTime limite = Historico.Limite;
            bool saiuSelecionado = false;
            int mantidos = 0;
            for (int i = trabalhos.Count - 1; i >= 0; i--)
            {
                if (mantidos < maximo && trabalhos[i].Hora >= limite)
                {
                    mantidos++;
                    continue;
                }
                Trabalho velho = trabalhos[i];
                trabalhos.RemoveAt(i);
                historico.Apagar(velho);
                ListViewItem item = ItemDe(velho);
                if (item != null)
                {
                    saiuSelecionado |= item.Selected;
                    lista.Items.Remove(item);
                }
            }
            if (saiuSelecionado && lista.Items.Count > 0)
                lista.Items[0].Selected = true;
            AtualizarContagem();
        }

        // Busca no histórico

        bool Bate(Trabalho t)
        {
            return Busca.Bate(t, termoBusca, Colunas, Modelo);
        }

        public void FocarBusca()
        {
            campoBusca.Focus();
            campoBusca.SelectAll();
        }

        void LimparBusca()
        {
            campoBusca.Text = "";
            atrasoBusca.Stop();
            AplicarBusca();
        }

        void AplicarBusca()
        {
            string termo = Busca.Normalizar(campoBusca.Text);
            if (termo == termoBusca)
                return;
            termoBusca = termo;
            MontarLista();
        }

        // Refaz a lista com as impressões que batem com a busca (todas, sem busca),
        // a mais nova em cima, mantendo selecionadas as que ainda aparecem.
        void MontarLista()
        {
            Trabalho focado = Selecionado;
            List<Trabalho> marcados = new List<Trabalho>();
            foreach (ListViewItem item in lista.SelectedItems)
                marcados.Add((Trabalho)item.Tag);
            Cursor antes = Cursor.Current;
            Cursor.Current = Cursors.WaitCursor;
            montandoLista = true;
            lista.BeginUpdate();
            try
            {
                lista.Items.Clear();
                for (int i = trabalhos.Count - 1; i >= 0; i--)
                {
                    Trabalho t = trabalhos[i];
                    if (!Bate(t))
                        continue;
                    ListViewItem item = NovoItem(t);
                    lista.Items.Add(item);
                    if (marcados.Contains(t))
                        item.Selected = true;
                    if (t == focado)
                        item.Focused = true;
                }
                if (lista.SelectedItems.Count == 0 && lista.Items.Count > 0)
                {
                    lista.Items[0].Selected = true;
                    lista.Items[0].Focused = true;
                }
            }
            finally
            {
                lista.EndUpdate();
                montandoLista = false;
                Cursor.Current = antes;
            }
            if (lista.FocusedItem != null)
                lista.FocusedItem.EnsureVisible();
            else if (lista.SelectedItems.Count > 0)
                lista.SelectedItems[0].EnsureVisible();
            AtualizarContagem();
            Carregar();
            if (termoBusca.Length > 0 && lista.Items.Count == 0)
                DefinirSituacao(trabalhos.Count == 0
                    ? "Não há impressões em " + Nome + " para buscar"
                    : "Nenhuma das " + trabalhos.Count + " impressões de " + Nome + " tem \"" + campoBusca.Text.Trim() + "\"");
        }

        void AtualizarContagem()
        {
            if (termoBusca.Length == 0)
                rotuloBusca.Text = "";
            else
            {
                int n = lista.Items.Count;
                rotuloBusca.Text = n == 0 ? "nenhuma" : n + " de " + trabalhos.Count;
                rotuloBusca.ForeColor = n == 0 ? Tema.Vermelho : Tema.TextoSuave;
            }
            barraBusca.PerformLayout();
        }

        ToolStripMenuItem MenuHistorico()
        {
            ToolStripMenuItem raiz = new ToolStripMenuItem("Histórico em disco");
            raiz.ToolTipText = "Vale para todas as abas Rede";
            ToolStripMenuItem guardar = new ToolStripMenuItem("Guardar as impressões no disco");
            guardar.Click += delegate { MudarGuardar(!Historico.Ligado); };
            raiz.DropDownItems.Add(guardar);
            raiz.DropDownItems.Add(new ToolStripSeparator());
            List<ToolStripMenuItem> maximos = new List<ToolStripMenuItem>();
            foreach (int n in Historico.OpcoesMaximo)
            {
                int valor = n;
                ToolStripMenuItem item = new ToolStripMenuItem("Manter as últimas " + n);
                item.Tag = n;
                item.Click += delegate { Historico.Maximo = valor; PodarTodas(); };
                raiz.DropDownItems.Add(item);
                maximos.Add(item);
            }
            raiz.DropDownItems.Add(new ToolStripSeparator());
            List<ToolStripMenuItem> dias = new List<ToolStripMenuItem>();
            foreach (int n in Historico.OpcoesDias)
            {
                int valor = n;
                ToolStripMenuItem item = new ToolStripMenuItem(n > 0 ? "Apagar depois de " + n + " dias" : "Não apagar pelo tempo");
                item.Tag = n;
                item.Click += delegate { Historico.Dias = valor; PodarTodas(); };
                raiz.DropDownItems.Add(item);
                dias.Add(item);
            }
            raiz.DropDownItems.Add(new ToolStripSeparator());
            raiz.DropDownItems.Add("Abrir a pasta do histórico", null, delegate { AbrirPastaHistorico(); });
            raiz.DropDownOpening += delegate
            {
                bool ligado = Historico.Ligado;
                guardar.Checked = ligado;
                foreach (ToolStripMenuItem item in maximos)
                    item.Checked = (int)item.Tag == Historico.Maximo;
                foreach (ToolStripMenuItem item in dias)
                    item.Checked = (int)item.Tag == Historico.Dias;
            };
            return raiz;
        }

        void MudarGuardar(bool ligar)
        {
            if (ligar == Historico.Ligado)
                return;
            if (!ligar)
            {
                DialogResult r = MessageBox.Show(this,
                    "As impressões já guardadas no disco serão apagadas, em todas as abas Rede.\n\n"
                    + "A lista de agora continua aqui até fechar o programa.",
                    "Parar de guardar o histórico", MessageBoxButtons.OKCancel, MessageBoxIcon.Question);
                if (r != DialogResult.OK)
                    return;
            }
            Historico.Ligado = ligar;
            foreach (AbaRede a in abertas)
            {
                if (ligar)
                    foreach (Trabalho t in a.trabalhos)
                        a.historico.Gravar(t);
                else
                    a.historico.ApagarPasta();
            }
            DefinirSituacao(ligar
                ? "O histórico das abas Rede volta a ser guardado no disco"
                : "O histórico das abas Rede não é mais guardado no disco");
        }

        static void PodarTodas()
        {
            foreach (AbaRede a in abertas)
                a.Podar();
        }

        void AbrirPastaHistorico()
        {
            try
            {
                System.IO.Directory.CreateDirectory(historico.Pasta);
                System.Diagnostics.Process.Start("explorer.exe", "\"" + historico.Pasta + "\"");
            }
            catch (Exception ex)
            {
                DefinirSituacao("Não foi possível abrir a pasta " + historico.Pasta + ": " + ex.Message);
            }
        }

        // Seleciona a impressão na lista, se ela ainda estiver no histórico.
        // Se a busca a esconde, a busca é limpa.
        public void MostrarTrabalho(Trabalho t)
        {
            ListViewItem item = ItemDe(t);
            if (item == null && termoBusca.Length > 0 && trabalhos.Contains(t))
            {
                LimparBusca();
                item = ItemDe(t);
            }
            if (item == null)
                return;
            lista.SelectedItems.Clear();
            item.Selected = true;
            item.Focused = true;
            item.EnsureVisible();
            lista.Focus();
        }

        Trabalho Selecionado
        {
            get
            {
                ListViewItem focado = lista.FocusedItem;
                if (focado != null && focado.Selected)
                    return (Trabalho)focado.Tag;
                return lista.SelectedItems.Count > 0 ? (Trabalho)lista.SelectedItems[0].Tag : null;
            }
        }

        public int QuantidadeSelecionadas { get { return lista.SelectedItems.Count; } }

        public override LadoComparacao LadoAtual
        {
            get
            {
                Trabalho t = Selecionado;
                return t == null ? null : Lado(t);
            }
        }

        LadoComparacao Lado(Trabalho t)
        {
            LadoComparacao lado = new LadoComparacao();
            lado.Titulo = Nome + "  #" + t.Numero + "  "
                + (t.Hora.Date == DateTime.Today ? t.Hora.ToString("HH:mm:ss") : t.Hora.ToString("dd/MM HH:mm:ss"));
            lado.Dados = t.Dados;
            lado.Colunas = Colunas;
            lado.Modelo = Modelo;
            return lado;
        }

        // A impressão recebida logo antes (a de baixo na lista sem busca, que tem a mais nova em cima).
        // Com busca, continua sendo a anterior de verdade, mesmo que ela esteja escondida.
        Trabalho Anterior(Trabalho t)
        {
            int i = trabalhos.IndexOf(t);
            return i > 0 ? trabalhos[i - 1] : null;
        }

        // Com duas selecionadas, compara as duas; com uma, compara com a anterior.
        // A mais antiga fica na esquerda.
        public void CompararSelecionadas()
        {
            Trabalho antiga, nova;
            if (lista.SelectedItems.Count == 2)
            {
                Trabalho x = (Trabalho)lista.SelectedItems[0].Tag, y = (Trabalho)lista.SelectedItems[1].Tag;
                bool xAntes = trabalhos.IndexOf(x) < trabalhos.IndexOf(y);
                antiga = xAntes ? x : y;
                nova = xAntes ? y : x;
            }
            else if (lista.SelectedItems.Count == 1)
            {
                nova = (Trabalho)lista.SelectedItems[0].Tag;
                antiga = Anterior(nova);
                if (antiga == null)
                {
                    DefinirSituacao("Não há impressão anterior à #" + nova.Numero + " para comparar");
                    return;
                }
            }
            else
            {
                DefinirSituacao("Selecione duas impressões com Ctrl + clique para comparar");
                return;
            }
            FormComparacao.Abrir(FindForm(), Lado(antiga), Lado(nova), Zoom);
        }

        public override void Carregar()
        {
            Trabalho t = Selecionado;
            if (t == null)
            {
                Visao.Limpar();
                return;
            }
            int comandos = Visao.Exibir(t.Dados, Colunas, Modelo, Zoom);
            if (termoBusca.Length > 0)
                Visao.MarcarBusca(termoBusca);
            // A prévia acabou de interpretar a impressão: aproveita para marcar a linha.
            t.AbreGaveta = Visao.AbreGaveta;
            t.Bipa = Visao.Bipa;
            t.SinaisModelo = Modelo;
            t.SinaisLidos = true;
            ListViewItem linha = ItemDe(t);
            if (linha != null)
                MostrarSinais(linha);
            string quando = t.Hora.Date == DateTime.Today ? "às " + t.Hora.ToString("HH:mm:ss") : "em " + t.Hora.ToString("dd/MM/yyyy HH:mm:ss");
            DefinirSituacao("Impressão #" + t.Numero + " de " + t.Origem + " " + quando
                + "  —  " + t.Dados.Length + " bytes  —  " + comandos + " comandos" + Sinais.Situacao(t.AbreGaveta, t.Bipa)
                + (t.FalhaRepasse != null ? "  —  repasse falhou: " + t.FalhaRepasse : ""));
        }

        class OpcaoRepasse
        {
            public string Texto;
            public string Impressora;
            public bool Endereco;
            public override string ToString() { return Texto; }
        }

        OpcaoRepasse RepasseEscolhido
        {
            get { return comboRepassar.SelectedItem as OpcaoRepasse; }
        }

        void PreencherRepasse()
        {
            OpcaoRepasse atual = RepasseEscolhido;
            PreencherRepasse(atual != null ? atual.Impressora : null, atual != null && atual.Endereco);
        }

        // Lista as impressoras do Windows de novo (pode ter instalado uma agora) sem perder a escolha.
        void PreencherRepasse(string impressora, bool endereco)
        {
            preenchendoRepasse = true;
            comboRepassar.BeginUpdate();
            comboRepassar.Items.Clear();
            OpcaoRepasse nenhum = new OpcaoRepasse();
            nenhum.Texto = "Não repassar";
            comboRepassar.Items.Add(nenhum);
            OpcaoRepasse rede = new OpcaoRepasse();
            rede.Texto = "Impressora de rede (IP:porta)";
            rede.Endereco = true;
            comboRepassar.Items.Add(rede);
            OpcaoRepasse escolhida = endereco ? rede : nenhum;
            foreach (string nome in Repassador.ImpressorasInstaladas())
            {
                OpcaoRepasse o = new OpcaoRepasse();
                o.Texto = nome;
                o.Impressora = nome;
                comboRepassar.Items.Add(o);
                if (impressora != null && string.Equals(nome, impressora, StringComparison.OrdinalIgnoreCase))
                    escolhida = o;
            }
            if (impressora != null && escolhida.Impressora == null)
            {
                OpcaoRepasse sumida = new OpcaoRepasse();
                sumida.Texto = impressora + " (não encontrada)";
                sumida.Impressora = impressora;
                comboRepassar.Items.Add(sumida);
                escolhida = sumida;
            }
            comboRepassar.SelectedItem = escolhida;
            comboRepassar.EndUpdate();
            preenchendoRepasse = false;
        }

        void RepasseMudou(bool trocouOpcao)
        {
            OpcaoRepasse o = RepasseEscolhido;
            bool endereco = o != null && o.Endereco;
            if (campoEndereco.Visible != endereco)
            {
                campoEndereco.Visible = endereco;
                barraDica.PerformLayout();
            }
            if (preenchendoRepasse || carregando)
                return;
            if (trocouOpcao && endereco)
                campoEndereco.Focus();
            string valor = "";
            if (endereco)
                valor = "tcp:" + campoEndereco.Text.Trim();
            else if (o != null && o.Impressora != null)
                valor = "impressora:" + o.Impressora;
            Config.Gravar(Chave("repassar"), valor);
            RevalidarRepasses();
        }

        // Um destino mudado em uma aba pode criar ou desfazer um laço em outra.
        static void RevalidarRepasses()
        {
            foreach (AbaRede a in abertas)
                if (!a.carregando)
                    a.MostrarConfigRepasse();
        }

        void MostrarConfigRepasse()
        {
            string problema;
            Destino d = DestinoRepasse(out problema);
            if (problema != null)
                MostrarRepasse(problema, Tema.Vermelho);
            else if (d != null && d.Impressora && RepasseEscolhido.Texto != d.Nome)
                MostrarRepasse("A impressora " + d.Descricao + " não está instalada neste Windows", Tema.Vermelho);
            else if (d != null)
                MostrarRepasse("Cada impressão recebida também vai para " + d.Descricao, Tema.TextoSuave);
            else
                MostrarRepasse("", Tema.TextoSuave);
        }

        void MostrarRepasse(string texto, Color cor)
        {
            rotuloRepasse.Text = texto;
            rotuloRepasse.ForeColor = cor;
            dicas.SetToolTip(rotuloRepasse, texto);
        }

        // null sem problema quando é "Não repassar".
        Destino DestinoRepasse(out string problema)
        {
            Destino d = DestinoEscolhido(out problema);
            if (d == null)
                return null;
            problema = Laco(d);
            return problema == null ? d : null;
        }

        Destino DestinoEscolhido(out string problema)
        {
            problema = null;
            OpcaoRepasse o = RepasseEscolhido;
            if (o == null)
                return null;
            if (o.Impressora != null)
                return Destino.DaImpressora(o.Impressora);
            if (!o.Endereco)
                return null;
            Destino d = Destino.DoEndereco(campoEndereco.Text);
            if (d == null)
            {
                problema = campoEndereco.Text.Trim().Length == 0
                    ? "Digite o IP:porta da impressora"
                    : "Endereço inválido. Use IP:porta, por exemplo 192.168.0.50:9100";
            }
            return d;
        }

        static AbaRede NaPorta(int porta)
        {
            foreach (AbaRede a in abertas)
                if ((a.servidor.Ativo ? a.servidor.Porta : (int)a.campoPorta.Value) == porta)
                    return a;
            return null;
        }

        // Impede mandar para a própria porta, direto ou passando por outras abas, o que repetiria a impressão sem parar.
        string Laco(Destino d)
        {
            List<string> caminho = new List<string>();
            Destino atual = d;
            for (int passo = 0; passo <= abertas.Count && atual != null && atual.Local; passo++)
            {
                AbaRede alvo = NaPorta(atual.Porta);
                if (alvo == null)
                    return null;
                if (alvo == this)
                    return caminho.Count == 0
                        ? "Esse endereço é a porta desta própria aba: a impressão voltaria para ela sem parar"
                        : "O repasse volta para esta aba passando por " + string.Join(", ", caminho.ToArray()) + ": a impressão ficaria rodando sem parar";
                caminho.Add(alvo.Nome);
                string ignorado;
                atual = alvo.DestinoEscolhido(out ignorado);
            }
            return null;
        }

        void Repassar(Trabalho t, bool deNovo)
        {
            string problema;
            Destino d = DestinoRepasse(out problema);
            if (d == null && problema == null)
            {
                if (deNovo)
                    DefinirSituacao("Escolha em Repassar para onde mandar a impressão");
                return;
            }
            if (problema != null)
            {
                MarcarRepasse(t, "não enviada", problema);
                MostrarRepasse("Impressão #" + t.Numero + " não repassada: " + problema, Tema.Vermelho);
                DefinirSituacao("Impressão #" + t.Numero + " não repassada: " + problema);
                return;
            }
            MarcarRepasse(t, "enviando...", null);
            string nomeTrabalho = "Visualizador ESC/POS - " + Nome + " #" + t.Numero;
            repassador.Enviar(d, t.Dados, nomeTrabalho, delegate(string falha)
            {
                NaTela(delegate { RepasseTerminou(t, d, falha); });
            });
        }

        void RepasseTerminou(Trabalho t, Destino d, string falha)
        {
            string hora = DateTime.Now.ToString("HH:mm:ss");
            if (falha == null)
            {
                MarcarRepasse(t, "enviada", null);
                MostrarRepasse("Impressão #" + t.Numero + " repassada para " + d.Descricao + " às " + hora, Tema.Verde);
                return;
            }
            MarcarRepasse(t, "falhou", falha);
            MostrarRepasse("Impressão #" + t.Numero + " não foi para " + d.Descricao + ": " + falha, Tema.Vermelho);
            DefinirSituacao("Impressão #" + t.Numero + " não foi repassada para " + d.Descricao + ": " + falha);
        }

        void MarcarRepasse(Trabalho t, string estado, string falha)
        {
            t.Repasse = estado;
            t.FalhaRepasse = falha;
            historico.GravarEstado(t);
            foreach (ListViewItem item in lista.Items)
            {
                if (item.Tag != t)
                    continue;
                item.SubItems[4].Text = estado;
                item.ForeColor = falha != null ? Tema.Vermelho : lista.ForeColor;
                item.ToolTipText = DicaDaLinha(t);
                break;
            }
        }

        void RepassarSelecionado()
        {
            Trabalho t = Selecionado;
            if (t != null)
                Repassar(t, true);
        }

        void SalvarTrabalho()
        {
            Trabalho t = Selecionado;
            if (t == null)
                return;
            using (SaveFileDialog dialogo = new SaveFileDialog())
            {
                dialogo.Title = "Salvar a impressão recebida";
                dialogo.Filter = "Impressão ESC/POS (*.prn)|*.prn";
                dialogo.FileName = NomeArquivo(Nome) + "-" + t.Numero + "-" + t.Hora.ToString("HHmmss") + ".prn";
                if (dialogo.ShowDialog(this) == DialogResult.OK)
                {
                    File.WriteAllBytes(dialogo.FileName, t.Dados);
                    DefinirSituacao("Impressão salva em " + dialogo.FileName);
                }
            }
        }

        void ApagarSelecionado()
        {
            if (lista.SelectedItems.Count == 0)
                return;
            ListViewItem[] itens = new ListViewItem[lista.SelectedItems.Count];
            lista.SelectedItems.CopyTo(itens, 0);
            int indice = itens[0].Index;
            lista.BeginUpdate();
            foreach (ListViewItem item in itens)
            {
                trabalhos.Remove((Trabalho)item.Tag);
                historico.Apagar((Trabalho)item.Tag);
                lista.Items.Remove(item);
            }
            lista.EndUpdate();
            AtualizarContagem();
            if (lista.Items.Count > 0)
                lista.Items[Math.Min(indice, lista.Items.Count - 1)].Selected = true;
            else
                Carregar();
        }

        void LimparTudo()
        {
            trabalhos.Clear();
            lista.Items.Clear();
            historico.Limpar();
            limpezas++;
            AtualizarContagem();
            Carregar();
            DefinirSituacao("Histórico limpo");
        }

        protected override void OnLayout(LayoutEventArgs e)
        {
            base.OnLayout(e);
            botaoLigar.Left = Math.Max(checkRede.Right + 16, cabecalho.Width - botaoLigar.Width - 14);
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                servidor.Parar();
                abertas.Remove(this);
                dicas.Dispose();
                atrasoBusca.Dispose();
                marcarSinais.Dispose();
            }
            base.Dispose(disposing);
        }
    }
}
