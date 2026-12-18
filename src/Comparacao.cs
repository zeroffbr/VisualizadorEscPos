using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Text;
using System.Windows.Forms;

namespace VisualizadorEscPos
{
    // Uma das duas impressões da comparação.
    class LadoComparacao
    {
        public string Titulo;
        public byte[] Dados;
        public int Colunas = 48;
        public Modelo Modelo = Modelo.Epson;
        public int Inicio, Fim;  // só uma via da impressão (Fim 0 = até o fim)

        public static byte[] LerArquivo(string caminho)
        {
            using (FileStream fs = new FileStream(caminho, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete))
            {
                byte[] dados = new byte[fs.Length];
                int lidos = 0;
                while (lidos < dados.Length)
                {
                    int n = fs.Read(dados, lidos, dados.Length - lidos);
                    if (n <= 0) break;
                    lidos += n;
                }
                if (lidos < dados.Length)
                    Array.Resize(ref dados, lidos);
                return dados;
            }
        }
    }

    // Alinha as linhas das duas impressões: as iguais ficam na mesma altura e, onde há
    // diferença, o lado mais curto ganha um espaço vazio para o resto continuar lado a lado.
    class AlinhamentoComparacao
    {
        // Acima disso (linhas da esquerda x linhas da direita, fora o começo e o fim iguais)
        // o trecho do meio inteiro conta como diferente, para não gastar memória demais.
        const long LimiteTabela = 4000000;

        public readonly List<Linha> Esquerda = new List<Linha>();
        public readonly List<Linha> Direita = new List<Linha>();
        public readonly List<int> MudadasEsquerda = new List<int>();
        public readonly List<int> MudadasDireita = new List<int>();
        // Índice em Esquerda onde começa cada trecho diferente (linha mudada ou espaço vazio).
        public readonly List<int> Trechos = new List<int>();

        readonly List<Linha> pendentesEsquerda = new List<Linha>();
        readonly List<Linha> pendentesDireita = new List<Linha>();

        public static AlinhamentoComparacao Calcular(List<Linha> a, List<Linha> b)
        {
            AlinhamentoComparacao r = new AlinhamentoComparacao();
            int n = a.Count, m = b.Count;
            string[] ka = new string[n];
            string[] kb = new string[m];
            for (int i = 0; i < n; i++) ka[i] = Chave(a[i]);
            for (int j = 0; j < m; j++) kb[j] = Chave(b[j]);

            int inicio = 0;
            while (inicio < n && inicio < m && ka[inicio] == kb[inicio])
            {
                r.Igual(a[inicio], b[inicio]);
                inicio++;
            }
            int fim = 0;
            while (fim < n - inicio && fim < m - inicio && ka[n - 1 - fim] == kb[m - 1 - fim])
                fim++;

            int n2 = n - inicio - fim, m2 = m - inicio - fim;
            if (n2 > 0 && m2 > 0 && (long)(n2 + 1) * (m2 + 1) <= LimiteTabela)
            {
                // Maior sequência comum entre os trechos do meio.
                int largura = m2 + 1;
                int[] t = new int[(n2 + 1) * largura];
                for (int i = n2 - 1; i >= 0; i--)
                    for (int j = m2 - 1; j >= 0; j--)
                        t[i * largura + j] = ka[inicio + i] == kb[inicio + j]
                            ? t[(i + 1) * largura + j + 1] + 1
                            : Math.Max(t[(i + 1) * largura + j], t[i * largura + j + 1]);
                int x = 0, y = 0;
                while (x < n2 && y < m2)
                {
                    if (ka[inicio + x] == kb[inicio + y])
                    {
                        r.Igual(a[inicio + x], b[inicio + y]);
                        x++;
                        y++;
                    }
                    else if (t[(x + 1) * largura + y] >= t[x * largura + y + 1])
                        r.pendentesEsquerda.Add(a[inicio + x++]);
                    else
                        r.pendentesDireita.Add(b[inicio + y++]);
                }
                while (x < n2) r.pendentesEsquerda.Add(a[inicio + x++]);
                while (y < m2) r.pendentesDireita.Add(b[inicio + y++]);
            }
            else
            {
                for (int i = 0; i < n2; i++) r.pendentesEsquerda.Add(a[inicio + i]);
                for (int j = 0; j < m2; j++) r.pendentesDireita.Add(b[inicio + j]);
            }
            r.FecharTrecho();

            for (int k = fim; k > 0; k--)
                r.Igual(a[n - k], b[m - k]);
            return r;
        }

        void Igual(Linha a, Linha b)
        {
            FecharTrecho();
            Esquerda.Add(a);
            Direita.Add(b);
        }

        void FecharTrecho()
        {
            if (pendentesEsquerda.Count == 0 && pendentesDireita.Count == 0)
                return;
            Trechos.Add(Esquerda.Count);
            int alturaEsquerda = 0, alturaDireita = 0;
            foreach (Linha l in pendentesEsquerda)
            {
                MudadasEsquerda.Add(Esquerda.Count);
                Esquerda.Add(l);
                alturaEsquerda += PainelCupom.AlturaDe(l);
            }
            foreach (Linha l in pendentesDireita)
            {
                MudadasDireita.Add(Direita.Count);
                Direita.Add(l);
                alturaDireita += PainelCupom.AlturaDe(l);
            }
            if (alturaEsquerda < alturaDireita)
                Esquerda.Add(Espaco(alturaDireita - alturaEsquerda));
            else if (alturaDireita < alturaEsquerda)
                Direita.Add(Espaco(alturaEsquerda - alturaDireita));
            pendentesEsquerda.Clear();
            pendentesDireita.Clear();
        }

        static Linha Espaco(int altura)
        {
            Linha l = new Linha();
            l.Espaco = altura;
            return l;
        }

        // Duas linhas são iguais quando saem iguais no papel: mesmo texto, estilo,
        // alinhamento e, para imagens, os mesmos pontos.
        static string Chave(Linha l)
        {
            StringBuilder sb = new StringBuilder();
            sb.Append((int)l.Tipo).Append('|').Append(l.Alinhamento).Append('|').Append(l.Recuo)
                .Append('|').Append(l.LarguraReferencia).Append('|');
            if (l.Tipo == TipoLinha.Corte || l.Tipo == TipoLinha.Aviso)
                sb.Append(l.Aviso);
            else if (l.Tipo == TipoLinha.Imagem)
            {
                bool[,] imagem = l.Imagem;
                int w = imagem == null ? 0 : imagem.GetLength(0);
                int h = imagem == null ? 0 : imagem.GetLength(1);
                int hash = 17;
                unchecked
                {
                    for (int y = 0; y < h; y++)
                        for (int x = 0; x < w; x++)
                            if (imagem[x, y])
                                hash = hash * 31 + y * w + x;
                }
                sb.Append(l.Descricao).Append('|').Append(w).Append('x').Append(h).Append('|').Append(hash);
            }
            else
                foreach (Trecho t in l.Trechos)
                {
                    Estilo e = t.Estilo;
                    sb.Append('{');
                    if (e != null)
                        sb.Append(e.Negrito ? 'N' : '-').Append(e.Sublinhado ? 'S' : '-').Append(e.Invertido ? 'I' : '-')
                            .Append(e.FonteB ? 'B' : '-').Append(e.Italico ? 'T' : '-').Append(e.Largura).Append(e.Altura);
                    sb.Append('}').Append(t.Texto.ToString());
                }
            return sb.ToString();
        }
    }

    // Janela com as duas impressões lado a lado, rolando juntas, com as linhas
    // diferentes marcadas: em vermelho na esquerda e em verde na direita.
    class FormComparacao : Form
    {
        const int Vao = 14;
        static readonly int[] Zooms = { 50, 75, 100, 125, 150, 200, 300 };

        readonly Panel topo = new Panel();
        readonly Label rotuloResumo = new Label();
        readonly Button botaoAnterior = new Button();
        readonly Button botaoProxima = new Button();
        readonly Panel cabecalhos = new Panel();
        readonly Label tituloEsquerda = new Label();
        readonly Label tituloDireita = new Label();
        readonly Panel rolagem = new Panel();
        readonly PainelCupom esquerda = new PainelCupom();
        readonly PainelCupom direita = new PainelCupom();
        readonly AlinhamentoComparacao alinhamento;
        int zoom;
        int atual = -1;
        bool ajustando;

        public static void Abrir(Form dono, LadoComparacao a, LadoComparacao b, float zoom)
        {
            FormComparacao form = new FormComparacao(a, b, zoom);
            if (dono != null)
            {
                form.Icon = dono.Icon;
                Rectangle area = Screen.FromControl(dono).WorkingArea;
                form.Location = new Point(
                    Math.Max(area.Left, Math.Min(area.Right - form.Width, dono.Left + (dono.Width - form.Width) / 2)),
                    Math.Max(area.Top, Math.Min(area.Bottom - form.Height, dono.Top + (dono.Height - form.Height) / 2)));
            }
            form.Show(dono);
        }

        FormComparacao(LadoComparacao a, LadoComparacao b, float zoomInicial)
        {
            Text = "Comparar impressões - Visualizador ESC/POS";
            BackColor = Tema.Fundo;
            Font = Tema.Fonte;
            KeyPreview = true;
            ShowInTaskbar = true;
            StartPosition = FormStartPosition.Manual;
            MinimumSize = new Size(640, 400);
            zoom = (int)Math.Round(zoomInicial * 100);

            InterpretadorEscPos ia = new InterpretadorEscPos(a.Dados ?? new byte[0], a.Colunas, a.Modelo, a.Inicio, a.Fim);
            ia.Interpretar();
            InterpretadorEscPos ib = new InterpretadorEscPos(b.Dados ?? new byte[0], b.Colunas, b.Modelo, b.Inicio, b.Fim);
            ib.Interpretar();
            alinhamento = AlinhamentoComparacao.Calcular(ia.Linhas, ib.Linhas);

            esquerda.Zoom = zoomInicial;
            direita.Zoom = zoomInicial;
            esquerda.Definir(alinhamento.Esquerda, a.Colunas);
            direita.Definir(alinhamento.Direita, b.Colunas);
            esquerda.Destacar(alinhamento.MudadasEsquerda, Tema.Vermelho);
            direita.Destacar(alinhamento.MudadasDireita, Tema.Verde);

            int diferencas = alinhamento.Trechos.Count;
            rotuloResumo.Text = diferencas == 0
                ? "As duas impressões saem iguais no papel."
                : (diferencas == 1 ? "1 trecho diferente" : diferencas + " trechos diferentes")
                    + ": em vermelho o que mudou ou só existe na esquerda, em verde o que mudou ou só existe na direita.";
            if (a.Colunas != b.Colunas || a.Modelo != b.Modelo)
                rotuloResumo.Text += "  Atenção: os dois lados estão com modelo ou colunas diferentes.";
            rotuloResumo.AutoSize = false;
            rotuloResumo.Dock = DockStyle.Fill;
            rotuloResumo.TextAlign = ContentAlignment.MiddleLeft;
            rotuloResumo.ForeColor = diferencas == 0 ? Tema.Verde : Tema.Texto;
            rotuloResumo.Padding = new Padding(12, 0, 0, 0);

            Botao(botaoAnterior, "Anterior", "Diferença anterior (Shift+F8)");
            Botao(botaoProxima, "Próxima", "Próxima diferença (F8)");
            botaoAnterior.Click += delegate { Passo(-1); };
            botaoProxima.Click += delegate { Passo(1); };
            // Sem diferenças os botões somem em vez de ficarem desabilitados, que no
            // tema escuro deixa o texto ilegível.
            botaoAnterior.Visible = botaoProxima.Visible = diferencas > 0;
            botaoProxima.Dock = DockStyle.Right;
            botaoAnterior.Dock = DockStyle.Right;

            topo.Dock = DockStyle.Top;
            topo.Height = 44;
            topo.BackColor = Tema.Superficie;
            topo.Padding = new Padding(0, 8, 10, 8);
            topo.Controls.Add(rotuloResumo);
            topo.Controls.Add(botaoAnterior);
            topo.Controls.Add(botaoProxima);

            Titulo(tituloEsquerda, a.Titulo);
            Titulo(tituloDireita, b.Titulo);
            cabecalhos.Dock = DockStyle.Top;
            cabecalhos.Height = 30;
            cabecalhos.BackColor = Tema.Fundo;
            cabecalhos.Controls.Add(tituloEsquerda);
            cabecalhos.Controls.Add(tituloDireita);

            rolagem.Dock = DockStyle.Fill;
            rolagem.AutoScroll = true;
            rolagem.BackColor = Tema.Fundo;
            rolagem.Controls.Add(esquerda);
            rolagem.Controls.Add(direita);
            rolagem.Resize += delegate { Ajustar(); };
            rolagem.Scroll += delegate { PosicionarTitulos(); };
            rolagem.Paint += delegate(object s, PaintEventArgs e)
            {
                int x = esquerda.Right + Vao / 2;
                using (Pen caneta = new Pen(Tema.Borda, 2))
                    e.Graphics.DrawLine(caneta, x, 0, x, rolagem.ClientSize.Height);
            };
            foreach (PainelCupom p in new PainelCupom[] { esquerda, direita })
            {
                p.MouseEnter += delegate(object s, EventArgs e) { ((Control)s).Focus(); };
                p.MouseWheel += delegate(object s, MouseEventArgs e)
                {
                    if ((Control.ModifierKeys & Keys.Control) == 0)
                        return;
                    HandledMouseEventArgs h = e as HandledMouseEventArgs;
                    if (h != null) h.Handled = true;
                    PassoZoom(e.Delta > 0 ? 1 : -1);
                };
            }

            Controls.Add(rolagem);
            Controls.Add(cabecalhos);
            Controls.Add(topo);

            Rectangle tela = Screen.PrimaryScreen.WorkingArea;
            int larguraIdeal = esquerda.LarguraIdeal + direita.LarguraIdeal + Vao + SystemInformation.VerticalScrollBarWidth + 20;
            Size = new Size(Math.Min(tela.Width, Math.Max(900, larguraIdeal)), Math.Min(tela.Height, 900));

            Tema.Aplicar(this);
            Shown += delegate
            {
                Ajustar();
                if (diferencas > 0)
                    Ir(0);
            };
        }

        static void Botao(Button botao, string texto, string dica)
        {
            botao.Text = texto;
            botao.FlatStyle = FlatStyle.Flat;
            botao.FlatAppearance.BorderSize = 0;
            botao.BackColor = Tema.Realce;
            botao.ForeColor = Tema.Texto;
            botao.Width = 90;
            botao.Margin = new Padding(4, 0, 0, 0);
            botao.Cursor = Cursors.Hand;
            new ToolTip().SetToolTip(botao, dica);
        }

        static void Titulo(Label rotulo, string texto)
        {
            rotulo.Text = texto ?? "";
            rotulo.AutoSize = false;
            rotulo.AutoEllipsis = true;
            rotulo.TextAlign = ContentAlignment.MiddleCenter;
            rotulo.Font = Tema.FonteForte;
            rotulo.ForeColor = Tema.Texto;
            rotulo.Height = 30;
        }

        void Ajustar()
        {
            if (ajustando)
                return;
            ajustando = true;
            try
            {
                Size area = rolagem.ClientSize;
                int meia = Math.Max(0, (area.Width - Vao) / 2);
                int larguraEsquerda = Math.Max(esquerda.LarguraIdeal, meia);
                int larguraDireita = Math.Max(direita.LarguraIdeal, area.Width - Vao - larguraEsquerda);
                int altura = Math.Max(area.Height, Math.Max(esquerda.TamanhoNecessario.Height, direita.TamanhoNecessario.Height));
                Point posicao = rolagem.AutoScrollPosition;
                esquerda.Bounds = new Rectangle(posicao.X, posicao.Y, larguraEsquerda, altura);
                direita.Bounds = new Rectangle(posicao.X + larguraEsquerda + Vao, posicao.Y, larguraDireita, altura);
                esquerda.Invalidate();
                direita.Invalidate();
                rolagem.Invalidate();
                PosicionarTitulos();
            }
            finally
            {
                ajustando = false;
            }
        }

        void PosicionarTitulos()
        {
            tituloEsquerda.SetBounds(esquerda.Left, 0, esquerda.Width, cabecalhos.Height);
            tituloDireita.SetBounds(direita.Left, 0, direita.Width, cabecalhos.Height);
        }

        void Passo(int direcao)
        {
            int total = alinhamento.Trechos.Count;
            if (total == 0)
                return;
            int proximo = atual < 0 ? (direcao > 0 ? 0 : total - 1) : (atual + direcao + total) % total;
            Ir(proximo);
        }

        void Ir(int trecho)
        {
            atual = trecho;
            Rectangle area = esquerda.AreaDaLinha(alinhamento.Trechos[trecho]);
            if (!area.IsEmpty)
            {
                int y = Math.Max(0, area.Top - rolagem.ClientSize.Height / 4);
                rolagem.AutoScrollPosition = new Point(-rolagem.AutoScrollPosition.X, y);
                Ajustar();
            }
            Text = "Comparar impressões (diferença " + (trecho + 1) + " de " + alinhamento.Trechos.Count + ") - Visualizador ESC/POS";
        }

        void PassoZoom(int direcao)
        {
            int i = Array.IndexOf(Zooms, zoom);
            if (i < 0) i = 2;
            i = Math.Max(0, Math.Min(Zooms.Length - 1, i + direcao));
            AplicarZoom(Zooms[i]);
        }

        void AplicarZoom(int novo)
        {
            zoom = novo;
            esquerda.Zoom = novo / 100f;
            direita.Zoom = novo / 100f;
            Ajustar();
        }

        protected override void OnKeyDown(KeyEventArgs e)
        {
            base.OnKeyDown(e);
            if (e.KeyCode == Keys.F8)
            {
                Passo(e.Shift ? -1 : 1);
                e.Handled = true;
            }
            else if (e.KeyCode == Keys.Escape)
            {
                Close();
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
                AplicarZoom(100);
                e.Handled = true;
            }
        }
    }
}
