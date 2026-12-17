using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Net.Sockets;
using System.Windows.Forms;

namespace VisualizadorEscPos
{
    class AbaRede : Aba
    {
        const int MaximoTrabalhos = 300;
        const int PortaInicial = 9100;
        static readonly int[] ColunasValidas = { 48, 42, 40, 32 };
        static readonly List<AbaRede> abertas = new List<AbaRede>();

        readonly int id;
        readonly bool formatoGuardado;
        bool carregando = true;
        readonly ServidorRede servidor = new ServidorRede();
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
        readonly ListView lista = new ListView();
        readonly Splitter divisor = new Splitter();
        readonly ToolTip dicas = new ToolTip();
        string erro;

        public event Action<AbaRede, Trabalho> ImpressaoRecebida;

        public AbaRede(int id)
        {
            this.id = id;
            abertas.Add(this);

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

            lista.Dock = DockStyle.Left;
            lista.Width = 346;
            lista.View = View.Details;
            lista.FullRowSelect = true;
            lista.HideSelection = false;
            lista.MultiSelect = false;
            lista.BorderStyle = BorderStyle.None;
            lista.Columns.Add("#", 44);
            lista.Columns.Add("Hora", 74);
            lista.Columns.Add("Bytes", 64, HorizontalAlignment.Right);
            lista.Columns.Add("Origem", 84);
            lista.Columns.Add("Repasse", 76);
            lista.ShowItemToolTips = true;
            lista.SelectedIndexChanged += delegate { Carregar(); };

            ContextMenuStrip menu = new ContextMenuStrip();
            menu.Renderer = new RenderizadorModerno();
            menu.Items.Add("Salvar como .prn...", null, delegate { SalvarTrabalho(); });
            menu.Items.Add("Repassar de novo", null, delegate { RepassarSelecionado(); });
            menu.Items.Add("Apagar", null, delegate { ApagarSelecionado(); });
            menu.Items.Add(new ToolStripSeparator());
            menu.Items.Add("Limpar histórico", null, delegate { LimparTudo(); });
            lista.ContextMenuStrip = menu;
            lista.KeyDown += delegate(object s, KeyEventArgs e) { if (e.KeyCode == Keys.Delete) ApagarSelecionado(); };

            divisor.Dock = DockStyle.Left;
            divisor.Width = 4;
            divisor.BackColor = Tema.Borda;

            Controls.Add(Visao);
            Controls.Add(divisor);
            Controls.Add(lista);
            Controls.Add(barraDica);
            Controls.Add(cabecalho);

            servidor.TrabalhoRecebido += delegate(Trabalho t) { NaTela(delegate { Receber(t); }); };
            servidor.Erro += delegate(string m) { NaTela(delegate { DefinirSituacao("Erro em " + Nome + ": " + m); }); };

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
        }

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
        public override string NomeImagem { get { return NomeArquivo(Nome) + ".png"; } }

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
        }

        public void Esquecer()
        {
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
            campoPorta.Enabled = !ligado;
            checkRede.Enabled = !ligado;
            botaoLigar.Text = ligado ? "Desligar" : "Ligar";
            botaoLigar.BackColor = ligado ? Tema.Realce : Tema.Acento;
            botaoLigar.ForeColor = ligado ? Tema.Texto : Color.White;
            rotuloDica.Text = PortaAcbr;
            dicas.SetToolTip(rotuloDica, "Porta que deve ser usada na impressora do Lógica");
            if (rotuloDica.Parent != null) rotuloDica.Parent.PerformLayout();
            cabecalho.Invalidate();
        }

        void Receber(Trabalho t)
        {
            trabalhos.Add(t);
            ListViewItem item = new ListViewItem(t.Numero.ToString());
            item.SubItems.Add(t.Hora.ToString("HH:mm:ss"));
            item.SubItems.Add(t.Dados.Length.ToString());
            item.SubItems.Add(t.Origem);
            item.SubItems.Add("");
            item.Tag = t;
            lista.Items.Insert(0, item);
            while (trabalhos.Count > MaximoTrabalhos)
            {
                Trabalho velho = trabalhos[0];
                trabalhos.RemoveAt(0);
                foreach (ListViewItem i in lista.Items)
                    if (i.Tag == velho) { lista.Items.Remove(i); break; }
            }
            lista.SelectedItems.Clear();
            item.Selected = true;
            item.Focused = true;
            Novidade = true;
            DefinirSituacao("Impressão #" + t.Numero + " recebida de " + t.Origem + " às " + t.Hora.ToString("HH:mm:ss")
                + "  —  " + t.Dados.Length + " bytes  —  " + trabalhos.Count + " no histórico");
            Repassar(t, false);
            if (ImpressaoRecebida != null)
                ImpressaoRecebida(this, t);
        }

        // Seleciona a impressão na lista, se ela ainda estiver no histórico.
        public void MostrarTrabalho(Trabalho t)
        {
            foreach (ListViewItem item in lista.Items)
            {
                if (item.Tag != t)
                    continue;
                lista.SelectedItems.Clear();
                item.Selected = true;
                item.Focused = true;
                item.EnsureVisible();
                lista.Focus();
                return;
            }
        }

        Trabalho Selecionado
        {
            get { return lista.SelectedItems.Count > 0 ? (Trabalho)lista.SelectedItems[0].Tag : null; }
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
            DefinirSituacao("Impressão #" + t.Numero + " de " + t.Origem + " às " + t.Hora.ToString("HH:mm:ss")
                + "  —  " + t.Dados.Length + " bytes  —  " + comandos + " comandos"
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
            foreach (ListViewItem item in lista.Items)
            {
                if (item.Tag != t)
                    continue;
                item.SubItems[4].Text = estado;
                item.ForeColor = falha != null ? Tema.Vermelho : lista.ForeColor;
                item.ToolTipText = falha != null ? "Repasse: " + falha : "";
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
            ListViewItem item = lista.SelectedItems[0];
            int indice = item.Index;
            trabalhos.Remove((Trabalho)item.Tag);
            lista.Items.Remove(item);
            if (lista.Items.Count > 0)
                lista.Items[Math.Min(indice, lista.Items.Count - 1)].Selected = true;
            else
                Carregar();
        }

        void LimparTudo()
        {
            trabalhos.Clear();
            lista.Items.Clear();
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
            }
            base.Dispose(disposing);
        }
    }
}
