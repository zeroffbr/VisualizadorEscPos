using System;
using System.Drawing;
using System.IO;
using System.Windows.Forms;

namespace VisualizadorEscPos
{
    class FormPrincipal : Form
    {
        readonly ToolStrip barra = new ToolStrip();
        readonly ToolStripButton botaoAbrir = new ToolStripButton("Abrir");
        readonly ToolStripButton botaoRecarregar = new ToolStripButton("Recarregar");
        readonly ToolStripButton botaoImagem = new ToolStripButton("Salvar");
        readonly ToolStripButton botaoAcompanhar = new ToolStripButton("Atualizar sozinho");
        readonly ToolStripButton botaoRede = new ToolStripButton("Rede");
        readonly ToolStripButton botaoComparar = new ToolStripButton("Comparar");
        readonly ToolStripDropDownButton botaoAvisos = new ToolStripDropDownButton("Avisos");
        readonly ToolStripButton botaoImpressao = new ToolStripButton("Impressão");
        readonly ToolStripButton botaoComandos = new ToolStripButton("Comandos");
        readonly ToolStripComboBox comboModelo = new ToolStripComboBox();
        readonly ToolStripComboBox comboColunas = new ToolStripComboBox();
        readonly ToolStripDropDownButton botaoZoom = new ToolStripDropDownButton("100%");
        readonly ToolStripButton botaoTema = new ToolStripButton("Tema escuro");
        static readonly int[] Zooms = { 50, 75, 100, 125, 150, 200, 300 };
        int zoomAtual = 100;
        readonly FaixaAbas faixa = new FaixaAbas();
        readonly Panel conteudo = new Panel();
        readonly ZonaVazia vazio = new ZonaVazia();
        readonly StatusStrip status = new StatusStrip();
        readonly ToolStripStatusLabel rotuloStatus = new ToolStripStatusLabel();
        bool sincronizando;
        readonly bool guardarRedes;
        readonly Avisos avisos;

        public FormPrincipal(string[] arquivosIniciais)
        {
            Text = "Visualizador ESC/POS";
            Width = 960;
            Height = 960;
            MinimumSize = new Size(640, 400);
            StartPosition = FormStartPosition.CenterScreen;
            KeyPreview = true;
            AllowDrop = true;
            BackColor = Tema.Fundo;
            Font = Tema.Fonte;
            Icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath);

            Botao(botaoAbrir, '\uE8E5', "Abrir arquivos de impressão (Ctrl+O)");
            Botao(botaoRecarregar, '\uE72C', "Ler o arquivo de novo (F5)");
            Botao(botaoImagem, '\uE74E', "Salvar a prévia em PNG, PDF ou texto");
            SoIcone(botaoRecarregar);
            SoIcone(botaoImagem);
            Botao(botaoAcompanhar, '\uE895', "Recarrega quando o arquivo for regravado por uma nova impressão");
            Botao(botaoRede, '\uE968', "Nova impressora de rede: recebe as impressões por TCP, sem precisar de arquivo. Abra uma aba para cada porta (9100, 9101...)");
            Botao(botaoComparar, '\uE89A', "Comparar duas impressões lado a lado, com o que mudou destacado. Numa aba Rede, selecione duas impressões com Ctrl + clique; senão, escolha um arquivo para comparar com a impressão aberta, ou dois arquivos");
            Botao(botaoImpressao, '\uE749', "Ver a prévia da impressão");
            Botao(botaoComandos, '\uE8FD', "Ver ao lado da prévia cada comando com a posição, os bytes e o significado. Clique numa linha do cupom para ver os comandos dela, ou num comando para ver as linhas");

            botaoAbrir.Click += delegate { EscolherArquivo(); };
            botaoRede.Click += delegate { AbrirRede(); };
            botaoComparar.Click += delegate { Comparar(); };
            botaoRecarregar.Click += delegate { if (Ativa != null) Ativa.Carregar(); };
            botaoImagem.Click += delegate { SalvarImagem(); };
            botaoAcompanhar.CheckOnClick = true;
            botaoAcompanhar.Checked = true;
            botaoAcompanhar.CheckedChanged += delegate
            {
                if (!sincronizando && Ativa != null)
                    Ativa.Acompanhar = botaoAcompanhar.Checked;
            };
            avisos = new Avisos(this);
            avisos.Abrir += delegate(AbaRede aba, Trabalho t)
            {
                faixa.Selecionada = aba;
                aba.MostrarTrabalho(t);
            };
            MontarAvisos();

            botaoImpressao.Alignment = ToolStripItemAlignment.Right;
            botaoComandos.Alignment = ToolStripItemAlignment.Right;
            botaoImpressao.Checked = true;
            botaoImpressao.Click += delegate { MostrarComandos(false); };
            botaoComandos.Click += delegate { MostrarComandos(true); };

            Combo(comboModelo, InterpretadorEscPos.NomesModelos, 0, 150);
            comboModelo.ToolTipText = "Modelo configurado na impressora do Lógica (Diebold usa Epson e compatíveis)";
            comboModelo.SelectedIndexChanged += delegate
            {
                if (sincronizando || Ativa == null) return;
                Ativa.Modelo = (Modelo)comboModelo.SelectedIndex;
                LembrarFormato(Ativa);
                Ativa.Carregar();
            };

            Combo(comboColunas, new object[] { "48", "42", "40", "32" }, 0, 52);
            comboColunas.ToolTipText = "Largura do papel em caracteres: 48 para 80 mm, 32 para 58 mm";
            comboColunas.SelectedIndexChanged += delegate
            {
                if (sincronizando || Ativa == null) return;
                Ativa.Colunas = ColunasEscolhidas;
                LembrarFormato(Ativa);
                Ativa.Carregar();
            };

            botaoZoom.Alignment = ToolStripItemAlignment.Right;
            botaoZoom.ToolTipText = "Zoom (Ctrl + roda do mouse)";
            botaoZoom.Image = Tema.Icone('\uE71E', Tema.TextoSuave, 14);
            foreach (int z in Zooms)
            {
                int valor = z;
                botaoZoom.DropDownItems.Add(z + "%", null, delegate { DefinirZoom(valor); });
            }

            barra.GripStyle = ToolStripGripStyle.Hidden;
            barra.Padding = new Padding(10, 6, 10, 6);
            barra.Renderer = new RenderizadorModerno();
            barra.Font = Tema.Fonte;
            barra.ImageScalingSize = new Size(16, 16);
            barra.Items.Add(botaoAbrir);
            barra.Items.Add(botaoRecarregar);
            barra.Items.Add(botaoImagem);
            barra.Items.Add(new ToolStripSeparator());
            barra.Items.Add(botaoAcompanhar);
            barra.Items.Add(botaoRede);
            barra.Items.Add(botaoAvisos);
            barra.Items.Add(botaoComparar);
            barra.Items.Add(new ToolStripSeparator());
            barra.Items.Add(new ToolStripLabel("Modelo"));
            barra.Items.Add(comboModelo);
            barra.Items.Add(new ToolStripLabel("Colunas"));
            barra.Items.Add(comboColunas);
            barra.Items.Add(botaoComandos);
            barra.Items.Add(botaoImpressao);

            faixa.SelecaoMudou += delegate { Sincronizar(); };
            faixa.PedirFechar += Fechar;

            conteudo.Dock = DockStyle.Fill;
            conteudo.BackColor = Tema.Fundo;
            conteudo.Controls.Add(vazio);
            conteudo.Controls.Add(faixa);
            vazio.BringToFront();
            vazio.Click += delegate { EscolherArquivo(); };

            botaoTema.Alignment = ToolStripItemAlignment.Right;
            botaoTema.Image = Tema.Icone('\uE708', Tema.TextoSuave, 14);
            botaoTema.DisplayStyle = botaoTema.Image != null ? ToolStripItemDisplayStyle.ImageAndText : ToolStripItemDisplayStyle.Text;
            botaoTema.ToolTipText = "Liga e desliga o tema escuro. A prévia continua em papel branco, como sai na impressora";
            botaoTema.Margin = new Padding(0, 0, 8, 0);
            botaoTema.CheckOnClick = true;
            botaoTema.Checked = Tema.Escuro;
            botaoTema.CheckedChanged += delegate { Tema.Escuro = botaoTema.Checked; };

            rotuloStatus.Spring = true;
            rotuloStatus.TextAlign = ContentAlignment.MiddleLeft;
            rotuloStatus.ForeColor = Tema.TextoSuave;
            status.Renderer = new RenderizadorModerno();
            status.SizingGrip = false;
            status.Padding = new Padding(10, 2, 10, 2);
            status.Font = new Font("Segoe UI", 9f);
            status.Items.Add(rotuloStatus);
            status.Items.Add(botaoZoom);
            status.Items.Add(botaoTema);

            Controls.Add(conteudo);
            Controls.Add(barra);
            Controls.Add(status);

            foreach (Control c in new Control[] { this, conteudo, vazio, faixa })
            {
                c.AllowDrop = true;
                c.DragEnter += AoArrastar;
                c.DragDrop += AoSoltar;
                c.DragLeave += delegate { vazio.Arrastando = false; };
            }

            Tema.Aplicar(this);
            Sincronizar();
            guardarRedes = arquivosIniciais != null;
            if (guardarRedes)
                RestaurarRedes();
            if (arquivosIniciais != null)
                foreach (string a in arquivosIniciais)
                    Abrir(a);
        }

        static void Botao(ToolStripButton botao, char glifo, string dica)
        {
            botao.Image = Tema.Icone(glifo, Tema.Texto, 16);
            botao.DisplayStyle = botao.Image != null ? ToolStripItemDisplayStyle.ImageAndText : ToolStripItemDisplayStyle.Text;
            botao.TextImageRelation = TextImageRelation.ImageBeforeText;
            botao.Padding = new Padding(6, 3, 6, 3);
            botao.Margin = new Padding(1, 0, 1, 0);
            botao.ToolTipText = dica;
        }

        void MontarAvisos()
        {
            botaoAvisos.Image = Tema.Icone('\uE7ED', Tema.Texto, 16);
            botaoAvisos.DisplayStyle = botaoAvisos.Image != null ? ToolStripItemDisplayStyle.Image : ToolStripItemDisplayStyle.Text;
            botaoAvisos.Padding = new Padding(6, 3, 2, 3);
            botaoAvisos.Margin = new Padding(1, 0, 1, 0);
            botaoAvisos.ToolTipText = "Avisos de impressão nova nas abas Rede quando o visualizador está minimizado ou atrás de outro programa";
            botaoAvisos.DropDown.Renderer = new RenderizadorModerno();
            OpcaoAviso("Mostrar aviso do Windows", "Mostra um aviso no canto da tela dizendo qual aba recebeu. Clique nele para ver a impressão.",
                avisos.Balao, delegate(bool v) { avisos.Balao = v; });
            OpcaoAviso("Piscar na barra de tarefas", "Pisca o botão do visualizador na barra de tarefas até você voltar para ele.",
                avisos.Piscar, delegate(bool v) { avisos.Piscar = v; });
            OpcaoAviso("Tocar um bipe", "Toca o som de exclamação do Windows a cada impressão recebida.",
                avisos.Bipe, delegate(bool v) { avisos.Bipe = v; });
        }

        void OpcaoAviso(string texto, string dica, bool marcado, Action<bool> gravar)
        {
            ToolStripMenuItem item = new ToolStripMenuItem(texto);
            item.ToolTipText = dica;
            item.CheckOnClick = true;
            item.Checked = marcado;
            item.CheckedChanged += delegate { gravar(item.Checked); };
            botaoAvisos.DropDownItems.Add(item);
        }

        static void SoIcone(ToolStripButton botao)
        {
            if (botao.Image != null)
                botao.DisplayStyle = ToolStripItemDisplayStyle.Image;
        }

        static void Combo(ToolStripComboBox combo, object[] itens, int indice, int largura)
        {
            combo.DropDownStyle = ComboBoxStyle.DropDownList;
            combo.FlatStyle = FlatStyle.Flat;
            combo.BackColor = Tema.Realce;
            combo.ForeColor = Tema.Texto;
            combo.Items.AddRange(itens);
            combo.SelectedIndex = indice;
            combo.AutoSize = false;
            combo.Width = largura;
            combo.Margin = new Padding(2, 0, 10, 0);
        }

        Aba Ativa { get { return faixa.Selecionada; } }

        int ColunasEscolhidas { get { return int.Parse((string)comboColunas.SelectedItem); } }

        float ZoomEscolhido { get { return zoomAtual / 100f; } }

        void DefinirZoom(int zoom)
        {
            zoomAtual = zoom;
            botaoZoom.Text = zoom + "%";
            if (!sincronizando && Ativa != null)
                Ativa.AplicarZoom(ZoomEscolhido);
        }

        void PassoZoom(int direcao)
        {
            int i = Array.IndexOf(Zooms, zoomAtual);
            if (i < 0) i = 2;
            i = Math.Max(0, Math.Min(Zooms.Length - 1, i + direcao));
            DefinirZoom(Zooms[i]);
        }

        protected override void OnKeyDown(KeyEventArgs e)
        {
            base.OnKeyDown(e);
            if (e.Control && e.KeyCode == Keys.O)
            {
                EscolherArquivo();
                e.Handled = true;
            }
            else if (e.Control && (e.KeyCode == Keys.W || e.KeyCode == Keys.F4))
            {
                if (Ativa != null) Fechar(Ativa);
                e.Handled = true;
            }
            else if (e.Control && (e.KeyCode == Keys.Oemplus || e.KeyCode == Keys.Add))
            {
                PassoZoom(1);
                e.Handled = true;
            }
            else if (e.Control && (e.KeyCode == Keys.OemMinus || e.KeyCode == Keys.Subtract))
            {
                PassoZoom(-1);
                e.Handled = true;
            }
            else if (e.Control && (e.KeyCode == Keys.D0 || e.KeyCode == Keys.NumPad0))
            {
                DefinirZoom(100);
                e.Handled = true;
            }
            else if (e.Control && e.KeyCode == Keys.F)
            {
                AbaRede rede = Ativa as AbaRede;
                if (rede != null)
                {
                    rede.FocarBusca();
                    e.Handled = e.SuppressKeyPress = true;
                }
            }
            else if (e.KeyCode == Keys.F5)
            {
                if (Ativa != null) Ativa.Carregar();
                e.Handled = true;
            }
        }

        protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
        {
            Keys tecla = keyData & Keys.KeyCode;
            if (tecla == Keys.Tab && (keyData & Keys.Control) != 0)
            {
                if (faixa.Abas.Count > 1)
                {
                    int i = faixa.Abas.IndexOf(Ativa) + ((keyData & Keys.Shift) != 0 ? -1 : 1);
                    faixa.Selecionada = faixa.Abas[(i + faixa.Abas.Count) % faixa.Abas.Count];
                }
                return true;
            }
            return base.ProcessCmdKey(ref msg, keyData);
        }

        void AoArrastar(object sender, DragEventArgs e)
        {
            bool arquivo = e.Data.GetDataPresent(DataFormats.FileDrop);
            e.Effect = arquivo ? DragDropEffects.Copy : DragDropEffects.None;
            vazio.Arrastando = arquivo;
        }

        void AoSoltar(object sender, DragEventArgs e)
        {
            vazio.Arrastando = false;
            string[] lista = e.Data.GetData(DataFormats.FileDrop) as string[];
            if (lista == null)
                return;
            foreach (string a in lista)
                if (File.Exists(a))
                    Abrir(a);
        }

        void EscolherArquivo()
        {
            using (OpenFileDialog dialogo = new OpenFileDialog())
            {
                dialogo.Title = "Abrir arquivo de impressão";
                dialogo.Filter = "Impressão ESC/POS (*.prn;*.txt;*.bin)|*.prn;*.txt;*.bin|Todos os arquivos (*.*)|*.*";
                dialogo.Multiselect = true;
                if (Ativa != null && Ativa.PastaInicial != null)
                    dialogo.InitialDirectory = Ativa.PastaInicial;
                if (dialogo.ShowDialog(this) == DialogResult.OK)
                    foreach (string a in dialogo.FileNames)
                        Abrir(a);
            }
        }

        void Abrir(string arquivo)
        {
            Abrir(arquivo, true);
        }

        void Abrir(string arquivo, bool usarLembrado)
        {
            string caminho = Path.GetFullPath(arquivo);
            foreach (Aba a in faixa.Abas)
            {
                AbaArquivo existente = a as AbaArquivo;
                if (existente != null && string.Equals(existente.Caminho, caminho, StringComparison.OrdinalIgnoreCase))
                {
                    faixa.Selecionada = existente;
                    existente.Carregar();
                    return;
                }
            }

            AbaArquivo aba = new AbaArquivo(caminho);
            Preparar(aba);
            Modelo modelo;
            int colunas;
            if (usarLembrado && FormatoArquivos.Procurar(caminho, out modelo, out colunas)
                && comboColunas.Items.Contains(colunas.ToString()))
            {
                aba.Modelo = modelo;
                aba.Colunas = colunas;
                if (aba == Ativa)
                    Sincronizar();
            }
            aba.Carregar();
        }

        static void LembrarFormato(Aba aba)
        {
            AbaArquivo arquivo = aba as AbaArquivo;
            if (arquivo != null)
                FormatoArquivos.Lembrar(arquivo.Caminho, arquivo.Modelo, arquivo.Colunas);
        }

        void AbrirRede()
        {
            Preparar(new AbaRede(AbaRede.ProximoId()));
            GravarRedes();
        }

        void RestaurarRedes()
        {
            AbaRede.MigrarConfigAntiga();
            foreach (string parte in Config.Texto("redes", "").Split(','))
            {
                int id;
                if (!int.TryParse(parte.Trim(), out id) || id < 1 || AbaRede.Existe(id))
                    continue;
                AbaRede rede = new AbaRede(id);
                Preparar(rede);
                if (Config.Logico("rede" + id + ".ligada", false))
                    rede.Ligar();
            }
            GravarRedes();
        }

        void GravarRedes()
        {
            if (!guardarRedes)
                return;
            System.Collections.Generic.List<string> ids = new System.Collections.Generic.List<string>();
            foreach (Aba a in faixa.Abas)
            {
                AbaRede rede = a as AbaRede;
                if (rede != null)
                    ids.Add(rede.Id.ToString());
            }
            Config.Gravar("redes", string.Join(",", ids.ToArray()));
        }

        protected override void OnFormClosing(FormClosingEventArgs e)
        {
            base.OnFormClosing(e);
            if (!e.Cancel)
            {
                GravarRedes();
                Historico.Esperar(3000);
            }
        }

        void Preparar(Aba aba)
        {
            aba.LigarArrastar(AoArrastar, AoSoltar);
            AbaRede propria = aba as AbaRede;
            if (propria == null || !propria.TemFormatoGuardado)
            {
                aba.Colunas = ColunasEscolhidas;
                aba.Modelo = (Modelo)comboModelo.SelectedIndex;
            }
            aba.Zoom = ZoomEscolhido;
            aba.Acompanhar = botaoAcompanhar.Checked;
            aba.MostrarComandos = botaoComandos.Checked;
            aba.Visible = false;
            aba.PedirZoom += PassoZoom;
            if (propria != null)
                propria.ImpressaoRecebida += avisos.Chegou;
            aba.SituacaoMudou += delegate(object s, EventArgs e)
            {
                Aba origem = (Aba)s;
                if (origem == Ativa)
                {
                    origem.Novidade = false;
                    rotuloStatus.Text = origem.Situacao;
                }
                faixa.Invalidate();
            };
            aba.TituloMudou += delegate(object s, EventArgs e)
            {
                if (s == Ativa)
                    Text = ((Aba)s).Titulo + " - Visualizador ESC/POS";
                faixa.Invalidate();
            };
            conteudo.Controls.Add(aba);
            Tema.Aplicar(aba);
            aba.BringToFront();
            faixa.Adicionar(aba);
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing && avisos != null)
                avisos.Dispose();
            base.Dispose(disposing);
        }

        void Fechar(Aba aba)
        {
            AbaRede rede = aba as AbaRede;
            if (rede != null)
            {
                if (rede.Ativo)
                    rede.Desligar();
                rede.Esquecer();
            }
            faixa.Remover(aba);
            conteudo.Controls.Remove(aba);
            aba.Dispose();
            if (rede != null)
                GravarRedes();
            Sincronizar();
        }

        void MostrarComandos(bool comandos)
        {
            botaoComandos.Checked = comandos;
            botaoImpressao.Checked = !comandos;
            foreach (Aba aba in faixa.Abas)
                aba.MostrarComandos = comandos;
        }

        void Sincronizar()
        {
            Aba aba = Ativa;
            bool tem = aba != null;
            foreach (Aba outra in faixa.Abas)
                outra.Visible = outra == aba;
            vazio.Visible = !tem;
            faixa.Visible = faixa.Abas.Count > 0;
            botaoRecarregar.Enabled = tem;
            botaoImagem.Enabled = tem;
            if (!tem)
            {
                Text = "Visualizador ESC/POS";
                rotuloStatus.Text = "Nenhum arquivo aberto";
                return;
            }

            sincronizando = true;
            comboModelo.SelectedIndex = (int)aba.Modelo;
            comboColunas.SelectedItem = aba.Colunas.ToString();
            DefinirZoom((int)Math.Round(aba.Zoom * 100));
            botaoAcompanhar.Checked = aba.Acompanhar;
            botaoAcompanhar.Enabled = aba.PermiteAcompanhar;
            sincronizando = false;

            Text = aba.Titulo + " - Visualizador ESC/POS";
            rotuloStatus.Text = aba.Situacao;
        }

        void Comparar()
        {
            Aba aba = Ativa;
            AbaRede rede = aba as AbaRede;
            if (rede != null && rede.QuantidadeSelecionadas == 2)
            {
                rede.CompararSelecionadas();
                return;
            }
            LadoComparacao atual = aba != null ? aba.LadoAtual : null;
            using (OpenFileDialog dialogo = new OpenFileDialog())
            {
                dialogo.Title = atual != null
                    ? "Comparar " + atual.Titulo + " com qual arquivo? (ou escolha dois arquivos)"
                    : "Escolha os dois arquivos para comparar";
                dialogo.Filter = "Impressão ESC/POS (*.prn;*.txt;*.bin)|*.prn;*.txt;*.bin|Todos os arquivos (*.*)|*.*";
                dialogo.Multiselect = true;
                if (aba != null && aba.PastaInicial != null)
                    dialogo.InitialDirectory = aba.PastaInicial;
                else if (Directory.Exists(Historico.PastaRaiz))
                    dialogo.InitialDirectory = Historico.PastaRaiz;
                if (dialogo.ShowDialog(this) != DialogResult.OK)
                    return;

                string[] nomes = dialogo.FileNames;
                LadoComparacao esquerda, direita;
                if (nomes.Length >= 2)
                {
                    // O arquivo gravado antes fica na esquerda.
                    string a = nomes[0], b = nomes[1];
                    if (File.GetLastWriteTime(b) < File.GetLastWriteTime(a))
                    {
                        string troca = a; a = b; b = troca;
                    }
                    esquerda = LadoDoArquivo(a, null);
                    if (esquerda == null)
                        return;
                    direita = LadoDoArquivo(b, esquerda);
                }
                else
                {
                    if (atual == null)
                    {
                        MessageBox.Show(this, "Escolha dois arquivos de uma vez (com Ctrl + clique), ou abra uma impressão antes para comparar com ela.",
                            "Comparar impressões", MessageBoxButtons.OK, MessageBoxIcon.Information);
                        return;
                    }
                    esquerda = atual;
                    direita = LadoDoArquivo(nomes[0], atual);
                }
                if (direita != null)
                    FormComparacao.Abrir(this, esquerda, direita, ZoomEscolhido);
            }
        }

        // Usa o modelo e as colunas lembrados para o arquivo; sem isso, os do outro lado
        // da comparação ou, se não houver, os da barra.
        LadoComparacao LadoDoArquivo(string arquivo, LadoComparacao referencia)
        {
            string caminho = Path.GetFullPath(arquivo);
            LadoComparacao lado = new LadoComparacao();
            lado.Titulo = Path.GetFileName(caminho);
            try
            {
                lado.Dados = LadoComparacao.LerArquivo(caminho);
            }
            catch (Exception ex)
            {
                MessageBox.Show(this, "Não foi possível ler " + caminho + ".\n\n" + ex.Message,
                    "Comparar impressões", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return null;
            }
            Modelo modelo;
            int colunas;
            if (FormatoArquivos.Procurar(caminho, out modelo, out colunas) && comboColunas.Items.Contains(colunas.ToString()))
            {
                lado.Modelo = modelo;
                lado.Colunas = colunas;
            }
            else if (referencia != null)
            {
                lado.Modelo = referencia.Modelo;
                lado.Colunas = referencia.Colunas;
            }
            else
            {
                lado.Modelo = (Modelo)comboModelo.SelectedIndex;
                lado.Colunas = ColunasEscolhidas;
            }
            return lado;
        }

        void SalvarImagem()
        {
            Aba aba = Ativa;
            if (aba == null)
                return;
            using (SaveFileDialog dialogo = new SaveFileDialog())
            {
                dialogo.Title = "Salvar a impressão";
                dialogo.Filter = "Imagem PNG (*.png)|*.png|Documento PDF (*.pdf)|*.pdf|Texto (*.txt)|*.txt";
                FormatoSaida ultimo;
                if (!Enum.TryParse(Config.Texto("formatoSalvar", ""), out ultimo))
                    ultimo = FormatoSaida.Png;
                dialogo.FilterIndex = (int)ultimo + 1;
                dialogo.FileName = aba.NomeSugerido;
                if (aba.PastaInicial != null)
                    dialogo.InitialDirectory = aba.PastaInicial;
                if (dialogo.ShowDialog(this) != DialogResult.OK)
                    return;
                FormatoSaida formato = Exportacao.FormatoPelaExtensao(dialogo.FileName)
                    ?? (FormatoSaida)Math.Max(0, Math.Min(2, dialogo.FilterIndex - 1));
                Config.Gravar("formatoSalvar", formato);
                try
                {
                    aba.Gravar(dialogo.FileName, formato);
                }
                catch (Exception ex)
                {
                    MessageBox.Show(this, "Não foi possível salvar " + dialogo.FileName + ".\n\n" + ex.Message,
                        "Visualizador ESC/POS", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                }
            }
        }

        public static int Exportar(string arquivo, string destino, FormatoSaida formato, int? colunas, Modelo? modelo)
        {
            try
            {
                using (FormPrincipal form = new FormPrincipal(null))
                {
                    form.comboColunas.SelectedItem = (colunas ?? 48).ToString();
                    form.comboModelo.SelectedIndex = (int)(modelo ?? Modelo.Epson);
                    form.botaoAcompanhar.Checked = false;
                    form.Abrir(arquivo, colunas == null && modelo == null);
                    return form.Ativa != null && form.Ativa.Gravar(destino, formato) ? 0 : 1;
                }
            }
            catch (Exception)
            {
                return 1;
            }
        }
    }
}
