using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Text;
using System.Windows.Forms;

namespace VisualizadorEscPos
{
    class PainelCupom : Control
    {
        const int Margem = 16;
        const int Topo = 20;
        const int EspacoLinha = 6;
        const int AlturaLinhaVazia = 30;
        const int AlturaCorte = 40;
        const int AlturaAviso = 30;

        List<Linha> linhas;
        int[] topos;
        int alturaLinhas;
        bool[] destacadas;
        Color corDestaque = Tema.Acento;
        int colunas = 48;
        float zoom = 1f;
        readonly Font fonteNormal = new Font("Consolas", 20f, FontStyle.Regular, GraphicsUnit.Pixel);
        readonly Font fonteNegrito = new Font("Consolas", 20f, FontStyle.Bold, GraphicsUnit.Pixel);
        readonly Font fonteAviso = new Font("Segoe UI", 15f, FontStyle.Italic, GraphicsUnit.Pixel);
        readonly Font fonteMensagem = new Font("Segoe UI", 11f, FontStyle.Regular, GraphicsUnit.Point);
        float avanco;
        float alturaFonte;

        public PainelCupom()
        {
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer
                | ControlStyles.UserPaint | ControlStyles.ResizeRedraw, true);
            BackColor = Tema.Fundo;
        }

        public void Definir(List<Linha> novasLinhas, int novasColunas)
        {
            linhas = novasLinhas;
            colunas = novasColunas;
            destacadas = null;
            topos = null;
            alturaLinhas = 0;
            if (linhas != null)
            {
                topos = new int[linhas.Count];
                for (int i = 0; i < linhas.Count; i++)
                {
                    topos[i] = alturaLinhas;
                    alturaLinhas += AlturaDe(linhas[i]);
                }
            }
            Invalidate();
        }

        public int QuantidadeLinhas { get { return linhas == null ? 0 : linhas.Count; } }
        public List<Linha> Linhas { get { return linhas; } }
        public int Colunas { get { return colunas; } }

        public void Destacar(ICollection<int> indices)
        {
            Destacar(indices, Tema.Acento);
        }

        public void Destacar(ICollection<int> indices, Color cor)
        {
            corDestaque = cor;
            destacadas = null;
            if (linhas != null && indices != null && indices.Count > 0)
            {
                destacadas = new bool[linhas.Count];
                foreach (int i in indices)
                    if (i >= 0 && i < linhas.Count)
                        destacadas[i] = true;
            }
            Invalidate();
        }

        float EsquerdaPapel(int larguraArea)
        {
            return Math.Max(20f, (larguraArea / zoom - LarguraPapel) / 2f);
        }

        public int LinhaEm(Point ponto)
        {
            if (linhas == null || linhas.Count == 0)
                return -1;
            float x = ponto.X / zoom;
            float y = ponto.Y / zoom - Topo - Margem;
            float x0 = EsquerdaPapel(Width);
            if (x < x0 || x > x0 + LarguraPapel || y < 0 || y >= alturaLinhas)
                return -1;
            int i = Array.BinarySearch(topos, (int)y);
            return i >= 0 ? i : ~i - 1;
        }

        public Rectangle AreaDaLinha(int indice)
        {
            if (linhas == null || indice < 0 || indice >= linhas.Count)
                return Rectangle.Empty;
            float x0 = EsquerdaPapel(Width);
            float topo = Topo + Margem + topos[indice];
            return Rectangle.FromLTRB((int)(x0 * zoom), (int)(topo * zoom),
                (int)Math.Ceiling((x0 + LarguraPapel) * zoom), (int)Math.Ceiling((topo + AlturaDe(linhas[indice])) * zoom));
        }

        public float Zoom
        {
            get { return zoom; }
            set { zoom = value; Invalidate(); }
        }

        public int LarguraPapel { get { return colunas * 12 + Margem * 2; } }

        int AlturaPapel
        {
            get
            {
                return Margem * 2 + alturaLinhas;
            }
        }

        public static int AlturaDe(Linha l)
        {
            if (l.Espaco > 0) return l.Espaco;
            if (l.Tipo == TipoLinha.Corte) return AlturaCorte;
            if (l.Tipo == TipoLinha.Aviso) return AlturaAviso;
            if (l.Tipo == TipoLinha.Imagem) return l.Imagem.GetLength(1);
            if (l.Vazia) return AlturaLinhaVazia;
            return l.AlturaPontos + EspacoLinha;
        }

        public int LarguraIdeal { get { return (int)Math.Ceiling((LarguraPapel + 40) * zoom); } }

        public Size TamanhoNecessario
        {
            get
            {
                if (linhas == null)
                    return new Size(0, 0);
                return new Size((int)Math.Ceiling((LarguraPapel + 40) * zoom), (int)Math.Ceiling((AlturaPapel + Topo * 2) * zoom));
            }
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.Clear(BackColor);

            if (linhas != null)
                Desenhar(g, zoom, EsquerdaPapel(Width), Topo, true, true);
        }

        public Bitmap GerarImagem()
        {
            Size tamanho = TamanhoNecessario;
            if (linhas == null || tamanho.Width <= 0 || tamanho.Height <= 0)
                return null;
            Bitmap imagem = new Bitmap(tamanho.Width, tamanho.Height);
            using (Graphics g = Graphics.FromImage(imagem))
            {
                // O PNG sai sempre com o fundo do tema claro, como antes.
                g.Clear(Tema.Clara.Fundo);
                Desenhar(g, zoom, EsquerdaPapel(tamanho.Width), Topo, false, true);
            }
            return imagem;
        }

        // Divide o cupom em páginas para o PDF. Devolve os limites de cada página,
        // medidos a partir da primeira linha: quebra depois de cada corte e sempre
        // no começo de uma linha, sem passar de alturaMaxima pontos por página.
        public List<int> Paginas(int alturaMaxima)
        {
            List<int> limites = new List<int>();
            limites.Add(0);
            if (linhas == null)
                return limites;
            int inicio = 0;
            int ultimoCorte = -1;
            for (int i = 0; i < linhas.Count; i++)
            {
                Linha l = linhas[i];
                bool conteudo = l.Tipo != TipoLinha.Texto || !l.Vazia;
                if (conteudo && l.Tipo != TipoLinha.Corte && ultimoCorte >= 0 && topos[ultimoCorte + 1] > inicio)
                {
                    inicio = topos[ultimoCorte + 1];
                    limites.Add(inicio);
                }
                int topo = topos[i];
                if (topo > inicio && topo + AlturaDe(l) - inicio > alturaMaxima)
                {
                    inicio = topo;
                    limites.Add(inicio);
                }
                if (l.Tipo == TipoLinha.Corte)
                    ultimoCorte = i;
                else if (conteudo)
                    ultimoCorte = -1;
            }
            limites.Add(alturaLinhas);
            return limites;
        }

        // Desenha só o papel, sem destaque, das linhas entre inicio e fim
        // (medidos como em Paginas), com a margem do papel em cima e embaixo.
        public Bitmap GerarFaixa(int inicio, int fim, float escala)
        {
            int largura = (int)Math.Ceiling(LarguraPapel * escala);
            int altura = (int)Math.Ceiling((fim - inicio + Margem * 2) * escala);
            if (linhas == null || largura <= 0 || altura <= 0)
                return null;
            Bitmap imagem = new Bitmap(largura, altura, System.Drawing.Imaging.PixelFormat.Format24bppRgb);
            using (Graphics g = Graphics.FromImage(imagem))
            {
                g.Clear(Color.White);
                g.SetClip(new RectangleF(0, Margem * escala, largura, (fim - inicio) * escala));
                Desenhar(g, escala, 0, -inicio, false, false);
            }
            return imagem;
        }

        void Desenhar(Graphics g, float escala, float x0, float topoPapel, bool comDestaque, bool comPapel)
        {
            if (avanco <= 0)
            {
                avanco = g.MeasureString("M", fonteNormal, PointF.Empty, StringFormat.GenericTypographic).Width;
                alturaFonte = fonteNormal.GetHeight(g);
            }

            g.TextRenderingHint = TextRenderingHint.AntiAliasGridFit;
            g.SmoothingMode = SmoothingMode.None;
            g.ScaleTransform(escala, escala);

            float y = topoPapel;
            int alturaPapel = AlturaPapel;

            if (comPapel)
            {
                g.SmoothingMode = SmoothingMode.AntiAlias;
                using (GraphicsPath papel = ContornoPapel(x0, y, LarguraPapel, alturaPapel))
                {
                    for (int i = 6; i >= 1; i--)
                    {
                        using (GraphicsPath sombra = ContornoPapel(x0 - i + 1, y + 2, LarguraPapel + 2 * i - 2, alturaPapel + i))
                        using (SolidBrush pincel = new SolidBrush(Color.FromArgb(7, 15, 23, 42)))
                            g.FillPath(pincel, sombra);
                    }
                    g.FillPath(Brushes.White, papel);
                }
                g.SmoothingMode = SmoothingMode.None;
            }

            y += Margem;
            float esquerda = x0 + Margem;
            int areaUtil = colunas * 12;

            RectangleF visivel = g.VisibleClipBounds;
            for (int i = 0; i < linhas.Count; i++)
            {
                Linha l = linhas[i];
                int altura = AlturaDe(l);
                if (y + altura < visivel.Top || y > visivel.Bottom)
                {
                    y += altura;
                    continue;
                }
                if (comDestaque && destacadas != null && destacadas[i])
                    DesenharDestaque(g, x0, y, altura);
                if (l.Espaco > 0)
                    DesenharEspaco(g, x0, y, altura);
                else if (l.Tipo == TipoLinha.Corte)
                    DesenharCorte(g, x0, y, l.Aviso);
                else if (l.Tipo == TipoLinha.Aviso)
                    DesenharAviso(g, esquerda, y, areaUtil, l);
                else if (l.Tipo == TipoLinha.Imagem)
                    DesenharImagem(g, esquerda, y, areaUtil, l);
                else if (!l.Vazia)
                    DesenharTexto(g, esquerda, y, areaUtil, l);
                y += altura;
            }
        }

        void DesenharDestaque(Graphics g, float x0, float y, int altura)
        {
            Color cor = Tema.NoPapel(corDestaque);
            using (SolidBrush fundo = new SolidBrush(Color.FromArgb(70, cor)))
                g.FillRectangle(fundo, x0, y, LarguraPapel, altura);
            using (SolidBrush barra = new SolidBrush(cor))
                g.FillRectangle(barra, x0, y, 4, altura);
        }

        // Lugar onde o outro lado da comparação tem linhas que este não tem.
        void DesenharEspaco(Graphics g, float x0, float y, int altura)
        {
            using (HatchBrush hachura = new HatchBrush(HatchStyle.WideDownwardDiagonal, Color.FromArgb(228, 231, 236), Color.White))
                g.FillRectangle(hachura, x0 + Margem, y, LarguraPapel - Margem * 2, altura);
        }

        static GraphicsPath ContornoPapel(float x, float y, float largura, float altura)
        {
            const float dente = 8f;
            GraphicsPath caminho = new GraphicsPath();
            caminho.AddLine(x, y, x + largura, y);
            caminho.AddLine(x + largura, y, x + largura, y + altura);
            int quantidade = Math.Max(1, (int)(largura / (dente * 2)));
            float passo = largura / quantidade;
            for (int i = 0; i < quantidade; i++)
            {
                float xa = x + largura - i * passo;
                caminho.AddLine(xa, y + altura, xa - passo / 2, y + altura - dente / 1.4f);
                caminho.AddLine(xa - passo / 2, y + altura - dente / 1.4f, xa - passo, y + altura);
            }
            caminho.CloseFigure();
            return caminho;
        }

        void DesenharTexto(Graphics g, float esquerda, float y, int areaUtil, Linha l)
        {
            int alturaLinha = l.AlturaPontos;
            float x = esquerda;
            if (l.LarguraReferencia > 0)
            {
                x += PosicaoBloco(l.LarguraReferencia, areaUtil, l.Alinhamento, l.Recuo);
                x += Math.Max(0, (l.LarguraReferencia - l.Pontos) / 2f);
            }
            else if (l.Alinhamento == 1)
                x += Math.Max(0, (areaUtil - l.Pontos) / 2f);
            else if (l.Alinhamento == 2)
                x += Math.Max(0, areaUtil - l.Pontos);

            foreach (Trecho t in l.Trechos)
            {
                Estilo es = t.Estilo;
                float w = es.LarguraPontos;
                float h = es.AlturaPontos;
                float topo = y + alturaLinha - h;
                string texto = t.Texto.ToString();

                if (es.Invertido)
                    g.FillRectangle(Brushes.Black, x, topo, w * texto.Length, h);

                Brush pincel = es.Invertido ? Brushes.White : Brushes.Black;
                Font fonte = es.Negrito ? fonteNegrito : fonteNormal;
                foreach (char c in texto)
                {
                    if (c != ' ')
                    {
                        GraphicsState estado = g.Save();
                        g.TranslateTransform(es.Italico ? x + h * 0.2f : x, topo);
                        if (es.Italico)
                            using (Matrix inclinacao = new Matrix(1, 0, -0.2f, 1, 0, 0))
                                g.MultiplyTransform(inclinacao);
                        g.ScaleTransform(w / avanco, h / alturaFonte);
                        g.DrawString(c.ToString(), fonte, pincel, 0, 0, StringFormat.GenericTypographic);
                        if (es.Negrito)
                            g.DrawString(c.ToString(), fonte, pincel, 0.6f, 0, StringFormat.GenericTypographic);
                        g.Restore(estado);
                    }
                    x += w;
                }

                if (es.Sublinhado)
                {
                    using (Pen caneta = new Pen(es.Invertido ? Color.White : Color.Black, 2f))
                        g.DrawLine(caneta, x - w * texto.Length, topo + h - 1, x, topo + h - 1);
                }
            }
        }

        public static float PosicaoBloco(int largura, int areaUtil, int alinhamento, int recuo)
        {
            if (alinhamento == 1)
                return Math.Max(0, (areaUtil - largura) / 2f);
            if (alinhamento == 2)
                return Math.Max(0, areaUtil - largura);
            return Math.Min(recuo, Math.Max(0, areaUtil - largura));
        }

        void DesenharImagem(Graphics g, float esquerda, float y, int areaUtil, Linha l)
        {
            Bitmap b = l.Cache as Bitmap;
            if (b == null)
            {
                int w = l.Imagem.GetLength(0), h = l.Imagem.GetLength(1);
                b = new Bitmap(w, h, System.Drawing.Imaging.PixelFormat.Format32bppArgb);
                System.Drawing.Imaging.BitmapData dados = b.LockBits(new Rectangle(0, 0, w, h),
                    System.Drawing.Imaging.ImageLockMode.WriteOnly, System.Drawing.Imaging.PixelFormat.Format32bppArgb);
                int[] pixels = new int[w * h];
                int preto = Color.FromArgb(255, 20, 20, 20).ToArgb();
                for (int yy = 0; yy < h; yy++)
                    for (int xx = 0; xx < w; xx++)
                        pixels[yy * w + xx] = l.Imagem[xx, yy] ? preto : 0;
                System.Runtime.InteropServices.Marshal.Copy(pixels, 0, dados.Scan0, pixels.Length);
                b.UnlockBits(dados);
                l.Cache = b;
            }
            float x = esquerda + PosicaoBloco(b.Width, areaUtil, l.Alinhamento, l.Recuo);
            InterpolationMode modo = g.InterpolationMode;
            PixelOffsetMode deslocamento = g.PixelOffsetMode;
            g.InterpolationMode = InterpolationMode.NearestNeighbor;
            g.PixelOffsetMode = PixelOffsetMode.Half;
            g.DrawImage(b, new RectangleF(x, y, b.Width, b.Height));
            g.InterpolationMode = modo;
            g.PixelOffsetMode = deslocamento;
        }

        void DesenharCorte(Graphics g, float x0, float y, string texto)
        {
            float meio = y + AlturaCorte / 2f;
            using (Pen caneta = new Pen(Color.FromArgb(150, 150, 150), 1.5f))
            {
                caneta.DashStyle = DashStyle.Dash;
                g.DrawLine(caneta, x0 - 12, meio, x0 + LarguraPapel + 12, meio);
            }
            SizeF tamanho = g.MeasureString(texto, fonteAviso);
            float xt = x0 + (LarguraPapel - tamanho.Width) / 2f;
            g.FillRectangle(Brushes.White, xt - 6, meio - tamanho.Height / 2f, tamanho.Width + 12, tamanho.Height);
            using (SolidBrush pincel = new SolidBrush(Color.FromArgb(120, 120, 120)))
                g.DrawString(texto, fonteAviso, pincel, xt, meio - tamanho.Height / 2f);
        }

        void DesenharAviso(Graphics g, float esquerda, float y, int areaUtil, Linha l)
        {
            SizeF tamanho = g.MeasureString(l.Aviso, fonteAviso);
            float x = esquerda;
            if (l.Alinhamento == 1)
                x += Math.Max(0, (areaUtil - tamanho.Width) / 2f);
            else if (l.Alinhamento == 2)
                x += Math.Max(0, areaUtil - tamanho.Width);
            using (SolidBrush pincel = new SolidBrush(Color.FromArgb(37, 99, 160)))
                g.DrawString(l.Aviso, fonteAviso, pincel, x, y + (AlturaAviso - tamanho.Height) / 2f);
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                fonteNormal.Dispose();
                fonteNegrito.Dispose();
                fonteAviso.Dispose();
                fonteMensagem.Dispose();
            }
            base.Dispose(disposing);
        }
    }
}
