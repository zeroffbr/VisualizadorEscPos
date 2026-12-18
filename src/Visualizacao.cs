using System;
using System.Collections.Generic;
using System.Drawing;
using System.Windows.Forms;

namespace VisualizadorEscPos
{
    class Visualizacao : Panel
    {
        const int LarguraListaMinima = 260;

        readonly SplitContainer divisao = new SplitContainer();
        readonly Panel rolagem = new Panel();
        readonly PainelCupom painel = new PainelCupom();
        readonly ListView lista = new ListView();
        readonly Timer atrasoSelecao = new Timer();
        List<Linha> linhas;
        readonly List<int> coloridos = new List<int>();
        bool selecionandoPeloCupom;
        bool ajustandoDivisao;

        static int larguraLista = Config.Inteiro("larguraComandos", 0);

        public event Action<int> PedirZoom;

        public Visualizacao()
        {
            Dock = DockStyle.Fill;
            BackColor = Tema.Fundo;

            rolagem.Dock = DockStyle.Fill;
            rolagem.AutoScroll = true;
            rolagem.BackColor = Tema.Fundo;
            rolagem.Controls.Add(painel);
            rolagem.Resize += delegate { AjustarPainel(); };
            painel.MouseEnter += delegate { painel.Focus(); };
            painel.MouseWheel += delegate(object s, MouseEventArgs e)
            {
                if ((Control.ModifierKeys & Keys.Control) == 0 || PedirZoom == null)
                    return;
                HandledMouseEventArgs h = e as HandledMouseEventArgs;
                if (h != null) h.Handled = true;
                PedirZoom(e.Delta > 0 ? 1 : -1);
            };
            painel.MouseDown += delegate(object s, MouseEventArgs e)
            {
                if (e.Button == MouseButtons.Left && MostrarComandos)
                    CliqueNoCupom(painel.LinhaEm(e.Location));
            };
            painel.MouseMove += delegate(object s, MouseEventArgs e)
            {
                Cursor cursor = MostrarComandos && painel.LinhaEm(e.Location) >= 0 ? Cursors.Hand : Cursors.Default;
                if (painel.Cursor != cursor)
                    painel.Cursor = cursor;
            };

            lista.Dock = DockStyle.Fill;
            lista.View = View.Details;
            lista.FullRowSelect = true;
            lista.HideSelection = false;
            lista.BorderStyle = BorderStyle.None;
            lista.Font = new Font("Consolas", 10f);
            lista.Columns.Add("Posição", 72);
            lista.Columns.Add("Significado", 420);
            lista.Columns.Add("Bytes", 250);
            lista.SelectedIndexChanged += delegate
            {
                if (selecionandoPeloCupom)
                    return;
                Descolorir();
                atrasoSelecao.Stop();
                atrasoSelecao.Start();
            };

            atrasoSelecao.Interval = 60;
            atrasoSelecao.Tick += delegate
            {
                atrasoSelecao.Stop();
                DestacarLinhasDosComandos();
            };

            divisao.Dock = DockStyle.Fill;
            divisao.Orientation = Orientation.Vertical;
            divisao.FixedPanel = FixedPanel.Panel2;
            divisao.BackColor = Tema.Borda;
            divisao.Panel1.BackColor = Tema.Fundo;
            divisao.Panel2.BackColor = Tema.Superficie;
            divisao.Panel1.Controls.Add(rolagem);
            divisao.Panel2.Controls.Add(lista);
            divisao.Panel2Collapsed = true;
            divisao.SplitterMoved += delegate
            {
                if (ajustandoDivisao || divisao.Panel2Collapsed)
                    return;
                larguraLista = divisao.Panel2.Width;
                Config.Gravar("larguraComandos", larguraLista);
            };
            divisao.Resize += delegate { if (!divisao.Panel2Collapsed) PosicionarDivisao(); };

            Controls.Add(divisao);
        }

        public Control[] AlvosDeArrastar { get { return new Control[] { this, divisao, divisao.Panel1, divisao.Panel2, rolagem, painel, lista }; } }

        public bool MostrarComandos
        {
            get { return !divisao.Panel2Collapsed; }
            set
            {
                if (value == MostrarComandos)
                    return;
                ajustandoDivisao = true;
                try
                {
                    divisao.Panel2Collapsed = !value;
                }
                finally
                {
                    ajustandoDivisao = false;
                }
                if (value)
                    PosicionarDivisao();
                else
                {
                    painel.Destacar(null);
                    painel.Cursor = Cursors.Default;
                    Descolorir();
                }
            }
        }

        void PosicionarDivisao()
        {
            int total = divisao.ClientSize.Width;
            if (total <= 0)
                return;
            int largura = larguraLista > 0 ? larguraLista : total - painel.LarguraIdeal - divisao.SplitterWidth;
            largura = Math.Max(LarguraListaMinima, largura);
            largura = Math.Min(largura, Math.Max(LarguraListaMinima, total - 200));
            int distancia = total - largura - divisao.SplitterWidth;
            if (distancia < 50 || distancia == divisao.SplitterDistance)
                return;
            ajustandoDivisao = true;
            try
            {
                divisao.SplitterDistance = distancia;
            }
            catch (InvalidOperationException) { }
            catch (ArgumentException) { }
            finally
            {
                ajustandoDivisao = false;
            }
        }

        public int Exibir(byte[] dados, int colunas, Modelo modelo, float zoom)
        {
            if (dados == null)
            {
                Limpar();
                return 0;
            }

            InterpretadorEscPos interpretador = new InterpretadorEscPos(dados, colunas, modelo);
            interpretador.Interpretar();

            linhas = interpretador.Linhas;
            painel.Zoom = zoom;
            painel.Definir(interpretador.Linhas, colunas);
            if (MostrarComandos && larguraLista <= 0)
                PosicionarDivisao();
            AjustarPainel();
            rolagem.AutoScrollPosition = new Point(0, 0);

            atrasoSelecao.Stop();
            selecionandoPeloCupom = true;
            lista.BeginUpdate();
            coloridos.Clear();
            lista.Items.Clear();
            foreach (Comando c in interpretador.Comandos)
            {
                ListViewItem item = new ListViewItem(c.Posicao.ToString("X4"));
                item.SubItems.Add(c.Significado);
                item.SubItems.Add(c.Bytes);
                if (c.Significado.StartsWith("texto:"))
                    item.ForeColor = Tema.Verde;
                else if (c.Significado.Contains("não reconhecido"))
                    item.ForeColor = Tema.Vermelho;
                else
                    item.ForeColor = Tema.Texto;
                lista.Items.Add(item);
            }
            lista.EndUpdate();
            selecionandoPeloCupom = false;
            return interpretador.Comandos.Count;
        }

        public void Limpar()
        {
            linhas = null;
            painel.Definir(null, 48);
            AjustarPainel();
            atrasoSelecao.Stop();
            selecionandoPeloCupom = true;
            coloridos.Clear();
            lista.Items.Clear();
            selecionandoPeloCupom = false;
        }

        void CliqueNoCupom(int indice)
        {
            atrasoSelecao.Stop();
            Linha l = indice >= 0 && linhas != null && indice < linhas.Count ? linhas[indice] : null;
            int primeiroDaFaixa = -1;
            selecionandoPeloCupom = true;
            lista.BeginUpdate();
            try
            {
                lista.SelectedIndices.Clear();
                Descolorir();
                painel.Destacar(l == null ? null : new int[] { indice });
                if (l != null)
                    foreach (int i in l.Origem())
                    {
                        if (i < 0 || i >= lista.Items.Count)
                            continue;
                        lista.Items[i].Selected = true;
                        lista.Items[i].BackColor = Tema.AcentoClaro;
                        coloridos.Add(i);
                        if (primeiroDaFaixa < 0 && i >= l.Primeiro)
                            primeiroDaFaixa = i;
                    }
                if (primeiroDaFaixa >= 0)
                    lista.Items[primeiroDaFaixa].Focused = true;
            }
            finally
            {
                lista.EndUpdate();
                selecionandoPeloCupom = false;
            }
            if (primeiroDaFaixa >= 0)
            {
                lista.EnsureVisible(Math.Min(l.Ultimo, lista.Items.Count - 1));
                lista.EnsureVisible(primeiroDaFaixa);
            }
        }

        void Descolorir()
        {
            foreach (int i in coloridos)
                if (i < lista.Items.Count)
                    lista.Items[i].BackColor = lista.BackColor;
            coloridos.Clear();
        }

        void DestacarLinhasDosComandos()
        {
            if (linhas == null || !MostrarComandos)
                return;
            int total = lista.Items.Count;
            bool[] escolhidos = new bool[total];
            int[] acumulado = new int[total + 1];
            foreach (int i in lista.SelectedIndices)
                if (i >= 0 && i < total)
                    escolhidos[i] = true;
            for (int i = 0; i < total; i++)
                acumulado[i + 1] = acumulado[i] + (escolhidos[i] ? 1 : 0);
            if (acumulado[total] == 0)
            {
                painel.Destacar(null);
                return;
            }

            List<int> achadas = new List<int>();
            for (int i = 0; i < linhas.Count; i++)
                if (VemDe(linhas[i], escolhidos, acumulado))
                    achadas.Add(i);
            painel.Destacar(achadas);
            if (achadas.Count > 0)
                RolarCupomAte(achadas[0]);
        }

        static bool VemDe(Linha l, bool[] escolhidos, int[] acumulado)
        {
            int total = escolhidos.Length;
            int ini = Math.Max(0, l.Primeiro);
            int fim = Math.Min(total - 1, l.Ultimo);
            if (l.Primeiro >= 0 && fim >= ini && acumulado[fim + 1] - acumulado[ini] > 0)
                return true;
            if (l.OrigemAlinhamento >= 0 && l.OrigemAlinhamento < total && escolhidos[l.OrigemAlinhamento])
                return true;
            foreach (Trecho t in l.Trechos)
                if (t.Origens != null)
                    foreach (int o in t.Origens)
                        if (o >= 0 && o < total && escolhidos[o])
                            return true;
            return false;
        }

        // Amarelo, que não se confunde com o azul da ligação comando-linha nem com o
        // vermelho e o verde da comparação. Fica igual nos dois temas, como o papel.
        static readonly Color CorBusca = Color.FromArgb(234, 179, 8);

        // Marca na prévia as linhas que têm o texto buscado e rola até a primeira.
        public int MarcarBusca(string termoNormalizado)
        {
            if (linhas == null)
                return 0;
            List<int> achadas = Busca.LinhasCom(linhas, termoNormalizado);
            painel.Destacar(achadas, CorBusca);
            if (achadas.Count > 0)
                RolarCupomAte(achadas[0]);
            return achadas.Count;
        }

        void RolarCupomAte(int indice)
        {
            Rectangle area = painel.AreaDaLinha(indice);
            if (area.IsEmpty)
                return;
            int deslocamento = -rolagem.AutoScrollPosition.Y;
            int alturaVisivel = rolagem.ClientSize.Height;
            if (area.Top >= deslocamento && area.Bottom <= deslocamento + alturaVisivel)
                return;
            int novo = Math.Max(0, area.Top - alturaVisivel / 3);
            rolagem.AutoScrollPosition = new Point(-rolagem.AutoScrollPosition.X, novo);
            AjustarPainel();
        }

        public void AplicarZoom(float zoom)
        {
            painel.Zoom = zoom;
            if (MostrarComandos && larguraLista <= 0)
                PosicionarDivisao();
            AjustarPainel();
        }

        void AjustarPainel()
        {
            Size necessario = painel.TamanhoNecessario;
            Size area = rolagem.ClientSize;
            Point posicao = rolagem.AutoScrollPosition;
            painel.Bounds = new Rectangle(posicao.X, posicao.Y, Math.Max(area.Width, necessario.Width), Math.Max(area.Height, necessario.Height));
            painel.Invalidate();
        }

        public Bitmap GerarImagem()
        {
            return painel.GerarImagem();
        }

        public bool GravarPdf(string destino, string titulo)
        {
            if (painel.Linhas == null)
                return false;
            Exportacao.GravarPdf(destino, titulo, painel);
            return true;
        }

        public bool GravarTexto(string destino)
        {
            if (painel.Linhas == null)
                return false;
            Exportacao.GravarTexto(destino, painel.Linhas, painel.Colunas);
            return true;
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
                atrasoSelecao.Dispose();
            base.Dispose(disposing);
        }
    }
}
