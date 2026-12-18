using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Text;
using System.Windows.Forms;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Runtime.CompilerServices;

namespace VisualizadorEscPos
{
    // Cores de um tema. Os campos são as "vagas" de cor: na troca de tema,
    // cada cor de uma vaga vira a cor da mesma vaga no outro tema.
    class Paleta
    {
        public Color Fundo, Superficie, Borda, Texto, TextoSuave, Acento, AcentoClaro, Realce,
            Verde, Vermelho, TextoNoAcento, TextoDesligado, AbaSobMouse, ZonaFundo, ZonaBorda, Campo;

        // Vagas usadas como fundo de controle e como cor de texto.
        public Color[] DeFundo { get { return new Color[] { Fundo, Superficie, Borda, Realce, AcentoClaro, Acento, Campo }; } }
        public Color[] DeTexto { get { return new Color[] { Texto, TextoSuave, Acento, Verde, Vermelho, TextoNoAcento, TextoDesligado }; } }
        public Color[] Todas
        {
            get
            {
                return new Color[] { Fundo, Superficie, Borda, Texto, TextoSuave, Acento, AcentoClaro, Realce,
                    Verde, Vermelho, TextoNoAcento, TextoDesligado, AbaSobMouse, ZonaFundo, ZonaBorda, Campo };
            }
        }
    }

    static class Tema
    {
        public static readonly Paleta Clara = new Paleta
        {
            Fundo = Color.FromArgb(236, 238, 242),
            Superficie = Color.FromArgb(255, 255, 255),
            Borda = Color.FromArgb(222, 225, 231),
            Texto = Color.FromArgb(31, 41, 55),
            TextoSuave = Color.FromArgb(107, 114, 128),
            Acento = Color.FromArgb(37, 99, 235),
            AcentoClaro = Color.FromArgb(225, 234, 253),
            Realce = Color.FromArgb(241, 243, 246),
            Verde = Color.FromArgb(22, 128, 72),
            Vermelho = Color.FromArgb(200, 45, 45),
            TextoNoAcento = Color.FromArgb(255, 255, 255),
            TextoDesligado = Color.FromArgb(170, 175, 182),
            AbaSobMouse = Color.FromArgb(226, 229, 235),
            ZonaFundo = Color.FromArgb(246, 247, 249),
            ZonaBorda = Color.FromArgb(196, 201, 210),
            Campo = Color.FromArgb(255, 255, 255),
        };

        public static readonly Paleta Escura = new Paleta
        {
            Fundo = Color.FromArgb(24, 25, 28),
            Superficie = Color.FromArgb(36, 37, 41),
            Borda = Color.FromArgb(58, 60, 66),
            Texto = Color.FromArgb(228, 230, 235),
            TextoSuave = Color.FromArgb(152, 158, 168),
            Acento = Color.FromArgb(96, 165, 250),
            AcentoClaro = Color.FromArgb(30, 48, 78),
            Realce = Color.FromArgb(48, 50, 56),
            Verde = Color.FromArgb(74, 222, 128),
            Vermelho = Color.FromArgb(248, 113, 113),
            TextoNoAcento = Color.FromArgb(17, 24, 39),
            TextoDesligado = Color.FromArgb(138, 144, 154),
            AbaSobMouse = Color.FromArgb(44, 46, 51),
            ZonaFundo = Color.FromArgb(32, 33, 37),
            ZonaBorda = Color.FromArgb(82, 86, 94),
            Campo = Color.FromArgb(28, 29, 33),
        };

        static Paleta atual = Config.Logico("temaEscuro", false) ? Escura : Clara;

        public static Color Fundo { get { return atual.Fundo; } }
        public static Color Superficie { get { return atual.Superficie; } }
        public static Color Borda { get { return atual.Borda; } }
        public static Color Texto { get { return atual.Texto; } }
        public static Color TextoSuave { get { return atual.TextoSuave; } }
        public static Color Acento { get { return atual.Acento; } }
        public static Color AcentoClaro { get { return atual.AcentoClaro; } }
        public static Color Realce { get { return atual.Realce; } }
        public static Color Verde { get { return atual.Verde; } }
        public static Color Vermelho { get { return atual.Vermelho; } }
        public static Color TextoNoAcento { get { return atual.TextoNoAcento; } }
        public static Color TextoDesligado { get { return atual.TextoDesligado; } }
        public static Color AbaSobMouse { get { return atual.AbaSobMouse; } }
        public static Color ZonaFundo { get { return atual.ZonaFundo; } }
        public static Color ZonaBorda { get { return atual.ZonaBorda; } }

        public static event EventHandler Mudou;

        public static bool Escuro
        {
            get { return atual == Escura; }
            set
            {
                if (value == Escuro)
                    return;
                Paleta antes = atual;
                atual = value ? Escura : Clara;
                Config.Gravar("temaEscuro", value);
                RedesenharIcones();
                List<Form> abertas = new List<Form>();
                foreach (Form f in Application.OpenForms)
                    abertas.Add(f);
                foreach (Form f in abertas)
                {
                    f.SuspendLayout();
                    try
                    {
                        Atualizar(f, antes, atual);
                    }
                    finally
                    {
                        f.ResumeLayout();
                    }
                    f.Invalidate(true);
                }
                if (Mudou != null)
                    Mudou(null, EventArgs.Empty);
            }
        }

        // A prévia continua papel branco nos dois temas, então o que é desenhado
        // em cima do papel (destaques da comparação e da ligação comando-linha)
        // usa sempre a cor do tema claro.
        public static Color NoPapel(Color cor)
        {
            int argb = cor.ToArgb();
            Color[] claras = Clara.Todas, escuras = Escura.Todas;
            for (int i = 0; i < claras.Length; i++)
                if (escuras[i].ToArgb() == argb || claras[i].ToArgb() == argb)
                    return Color.FromArgb(cor.A, claras[i]);
            return cor;
        }

        // Ajusta as cores que os controles não tiram do Tema sozinhos (campos de
        // texto, listas, barras de rolagem, barra de título). Chame depois de
        // montar uma janela ou uma aba.
        public static void Aplicar(Control raiz)
        {
            Atualizar(raiz, atual, atual);
        }

        static Color? Trocar(Color cor, Color[] de, Color[] para)
        {
            if (cor.A == 0)
                return null;
            int argb = cor.ToArgb();
            for (int i = 0; i < de.Length; i++)
                if (de[i].ToArgb() == argb)
                    return para[i];
            return null;
        }

        static bool EhCampo(Control c)
        {
            return c is TextBoxBase || c is ListView || c is ListBox || c is ComboBox || c is UpDownBase;
        }

        static void Atualizar(Control c, Paleta de, Paleta para)
        {
            bool campo = EhCampo(c);
            Color? fundo = campo && c.BackColor.ToArgb() == de.Campo.ToArgb()
                ? para.Campo : Trocar(c.BackColor, de.DeFundo, para.DeFundo);
            if (fundo.HasValue)
                c.BackColor = fundo.Value;
            else if (campo)
                c.BackColor = para.Campo;

            Color? texto = Trocar(c.ForeColor, de.DeTexto, para.DeTexto);
            if (texto.HasValue)
                c.ForeColor = texto.Value;
            else if (campo || c is Form)
                c.ForeColor = para.Texto;

            ButtonBase botao = c as ButtonBase;
            if (botao != null && botao.FlatStyle == FlatStyle.Flat)
            {
                Color? borda = Trocar(botao.FlatAppearance.BorderColor, de.DeFundo, para.DeFundo);
                if (borda.HasValue)
                    botao.FlatAppearance.BorderColor = borda.Value;
            }

            ListView lista = c as ListView;
            if (lista != null)
            {
                PrepararCabecalho(lista);
                AtualizarItens(lista, de, para);
            }

            ToolStrip barra = c as ToolStrip;
            if (barra != null)
                AtualizarItens(barra.Items, de, para);

            Nativo(c);

            foreach (Control filho in c.Controls)
                Atualizar(filho, de, para);
        }

        // No tema escuro o Windows desenha o texto do cabeçalho em preto e, nas
        // linhas selecionadas ou sob o mouse, ignora a cor do item e usa texto
        // escuro. Então ali a lista inteira é desenhada aqui; no tema claro
        // continua o desenho normal do Windows.
        static readonly ConditionalWeakTable<ListView, object> listasPreparadas = new ConditionalWeakTable<ListView, object>();

        static void PrepararCabecalho(ListView lista)
        {
            object marca;
            if (!listasPreparadas.TryGetValue(lista, out marca))
            {
                listasPreparadas.Add(lista, new object());
                lista.DrawColumnHeader += DesenharCabecalho;
                lista.DrawItem += DesenharItem;
                lista.DrawSubItem += DesenharCelula;
                lista.GotFocus += delegate { if (Escuro) lista.Invalidate(); };
                lista.LostFocus += delegate { if (Escuro) lista.Invalidate(); };
            }
            if (lista.OwnerDraw != Escuro)
            {
                lista.OwnerDraw = Escuro;
                lista.Invalidate();
            }
        }

        static void DesenharCabecalho(object sender, DrawListViewColumnHeaderEventArgs e)
        {
            if (!Escuro)
            {
                e.DrawDefault = true;
                return;
            }
            Rectangle r = e.Bounds;
            using (SolidBrush fundo = new SolidBrush(Superficie))
                e.Graphics.FillRectangle(fundo, r);
            using (Pen caneta = new Pen(Borda))
            {
                e.Graphics.DrawLine(caneta, r.Left, r.Bottom - 1, r.Right, r.Bottom - 1);
                e.Graphics.DrawLine(caneta, r.Right - 1, r.Top + 4, r.Right - 1, r.Bottom - 5);
            }
            TextFormatFlags alinhamento = TextFormatFlags.Left;
            if (e.Header.TextAlign == HorizontalAlignment.Right)
                alinhamento = TextFormatFlags.Right;
            else if (e.Header.TextAlign == HorizontalAlignment.Center)
                alinhamento = TextFormatFlags.HorizontalCenter;
            Rectangle texto = Rectangle.FromLTRB(r.Left + 6, r.Top, r.Right - 6, r.Bottom);
            TextRenderer.DrawText(e.Graphics, e.Header.Text, e.Font, texto, TextoSuave,
                alinhamento | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis
                | TextFormatFlags.NoPrefix | TextFormatFlags.SingleLine);
        }

        static readonly Color SelecaoComFoco = Color.FromArgb(38, 79, 140);
        static readonly Color SelecaoSemFoco = Color.FromArgb(54, 64, 84);

        static Color FundoDoItem(ListViewItem item)
        {
            ListView lista = item.ListView;
            if (item.Selected && lista.Focused)
                return SelecaoComFoco;
            // Itens pintados de propósito (ligação comando-linha) mantêm a cor.
            if (item.BackColor.ToArgb() != lista.BackColor.ToArgb())
                return item.BackColor;
            return item.Selected ? SelecaoSemFoco : lista.BackColor;
        }

        static void DesenharItem(object sender, DrawListViewItemEventArgs e)
        {
            if (!Escuro)
            {
                e.DrawDefault = true;
                return;
            }
            using (SolidBrush fundo = new SolidBrush(FundoDoItem(e.Item)))
                e.Graphics.FillRectangle(fundo, e.Bounds);
        }

        static void DesenharCelula(object sender, DrawListViewSubItemEventArgs e)
        {
            if (!Escuro)
            {
                e.DrawDefault = true;
                return;
            }
            ListView lista = (ListView)sender;
            Rectangle r = e.Bounds;
            // Para a primeira coluna o Windows devolve a linha inteira.
            if (e.ColumnIndex == 0 && lista.Columns.Count > 0)
                r.Width = lista.Columns[0].Width;
            using (SolidBrush fundo = new SolidBrush(FundoDoItem(e.Item)))
                e.Graphics.FillRectangle(fundo, r);
            bool doItem = e.Item.UseItemStyleForSubItems || e.SubItem == null;
            Color cor = doItem ? e.Item.ForeColor : e.SubItem.ForeColor;
            Font fonte = doItem ? e.Item.Font : e.SubItem.Font;
            string texto = e.SubItem != null ? e.SubItem.Text : e.Item.Text;
            TextFormatFlags alinhamento = TextFormatFlags.Left;
            HorizontalAlignment a = e.Header != null ? e.Header.TextAlign : HorizontalAlignment.Left;
            if (a == HorizontalAlignment.Right)
                alinhamento = TextFormatFlags.Right;
            else if (a == HorizontalAlignment.Center)
                alinhamento = TextFormatFlags.HorizontalCenter;
            Rectangle area = Rectangle.FromLTRB(r.Left + 6, r.Top, r.Right - 6, r.Bottom);
            TextRenderer.DrawText(e.Graphics, texto, fonte, area, cor,
                alinhamento | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis
                | TextFormatFlags.NoPrefix | TextFormatFlags.SingleLine);
        }

        static void AtualizarItens(ListView lista, Paleta de, Paleta para)
        {
            if (lista.Items.Count == 0)
                return;
            lista.BeginUpdate();
            try
            {
                foreach (ListViewItem item in lista.Items)
                {
                    Color? texto = Trocar(item.ForeColor, de.DeTexto, para.DeTexto);
                    item.ForeColor = texto ?? lista.ForeColor;
                    Color? fundo = item.BackColor.ToArgb() == de.Campo.ToArgb()
                        ? para.Campo : Trocar(item.BackColor, de.DeFundo, para.DeFundo);
                    if (fundo.HasValue)
                        item.BackColor = fundo.Value;
                }
            }
            finally
            {
                lista.EndUpdate();
            }
        }

        static void AtualizarItens(ToolStripItemCollection itens, Paleta de, Paleta para)
        {
            foreach (ToolStripItem item in itens)
            {
                Color? texto = Trocar(item.ForeColor, de.DeTexto, para.DeTexto);
                if (texto.HasValue)
                    item.ForeColor = texto.Value;
                ToolStripDropDownItem menu = item as ToolStripDropDownItem;
                if (menu != null && menu.HasDropDownItems)
                    AtualizarItens(menu.DropDownItems, de, para);
            }
        }

        // Barras de rolagem, cabeçalho das listas e barra de título escuros
        // (Windows 10 1809 ou mais novo; nos outros fica como antes).
        static void Nativo(Control c)
        {
            bool janela = c is Form;
            bool rolagem = c is ListView || (c is TextBoxBase && ((TextBoxBase)c).Multiline)
                || (c is ScrollableControl && ((ScrollableControl)c).AutoScroll);
            if (!janela && !rolagem)
                return;
            if (!c.IsHandleCreated)
            {
                EventHandler criado = null;
                criado = delegate
                {
                    c.HandleCreated -= criado;
                    Nativo(c);
                };
                c.HandleCreated += criado;
                return;
            }
            try
            {
                if (janela)
                    BarraDeTitulo(c.Handle, Escuro);
                else
                {
                    SetWindowTheme(c.Handle, Escuro ? "DarkMode_Explorer" : null, null);
                    if (c is ListView)
                    {
                        IntPtr cabecalho = SendMessage(c.Handle, 0x101F /* LVM_GETHEADER */, IntPtr.Zero, IntPtr.Zero);
                        if (cabecalho != IntPtr.Zero)
                            SetWindowTheme(cabecalho, Escuro ? "DarkMode_ItemsView" : null, null);
                    }
                }
            }
            catch (DllNotFoundException) { }
            catch (EntryPointNotFoundException) { }
        }

        static void BarraDeTitulo(IntPtr janela, bool escuro)
        {
            int valor = escuro ? 1 : 0;
            // 20 a partir do Windows 10 20H1; 19 nas versões de 2019.
            if (DwmSetWindowAttribute(janela, 20, ref valor, 4) != 0)
                DwmSetWindowAttribute(janela, 19, ref valor, 4);
            // Faz o Windows redesenhar a moldura já com a cor nova.
            SetWindowPos(janela, IntPtr.Zero, 0, 0, 0, 0, 0x0001 | 0x0002 | 0x0004 | 0x0010 | 0x0020);
        }

        [DllImport("uxtheme.dll", CharSet = CharSet.Unicode)]
        static extern int SetWindowTheme(IntPtr hWnd, string pszSubAppName, string pszSubIdList);

        [DllImport("dwmapi.dll")]
        static extern int DwmSetWindowAttribute(IntPtr hwnd, int attr, ref int attrValue, int attrSize);

        [DllImport("user32.dll")]
        static extern IntPtr SendMessage(IntPtr hWnd, int msg, IntPtr wParam, IntPtr lParam);

        [DllImport("user32.dll")]
        static extern bool SetWindowPos(IntPtr hWnd, IntPtr insertAfter, int x, int y, int cx, int cy, uint flags);

        public static readonly Font Fonte = new Font("Segoe UI", 9.5f);
        public static readonly Font FonteForte = new Font("Segoe UI Semibold", 9.5f);

        static readonly string fonteIcones = DescobrirFonteIcones();

        static string DescobrirFonteIcones()
        {
            using (InstalledFontCollection instaladas = new InstalledFontCollection())
            {
                string achada = null;
                foreach (FontFamily f in instaladas.Families)
                {
                    if (f.Name == "Segoe Fluent Icons") return f.Name;
                    if (f.Name == "Segoe MDL2 Assets") achada = f.Name;
                }
                return achada;
            }
        }

        // Ícones desenhados com uma cor do tema; na troca de tema são redesenhados
        // no mesmo Bitmap com a cor nova, sem precisar trocar a imagem dos botões.
        class IconeDoTema
        {
            public WeakReference Imagem;
            public char Glifo;
            public int Tamanho;
            public int Vaga;
        }

        static readonly List<IconeDoTema> icones = new List<IconeDoTema>();

        public static Bitmap Icone(char glifo, Color cor, int tamanho)
        {
            if (fonteIcones == null)
                return null;
            Bitmap b = new Bitmap(tamanho, tamanho);
            DesenharIcone(b, glifo, cor, tamanho);
            Color[] vagas = atual.Todas;
            for (int i = 0; i < vagas.Length; i++)
                if (vagas[i].ToArgb() == cor.ToArgb())
                {
                    IconeDoTema registro = new IconeDoTema();
                    registro.Imagem = new WeakReference(b);
                    registro.Glifo = glifo;
                    registro.Tamanho = tamanho;
                    registro.Vaga = i;
                    icones.Add(registro);
                    break;
                }
            return b;
        }

        static void DesenharIcone(Bitmap b, char glifo, Color cor, int tamanho)
        {
            using (Graphics g = Graphics.FromImage(b))
            using (Font f = new Font(fonteIcones, tamanho * 0.72f, GraphicsUnit.Pixel))
            using (SolidBrush pincel = new SolidBrush(cor))
            using (StringFormat formato = new StringFormat())
            {
                g.Clear(Color.Transparent);
                formato.Alignment = StringAlignment.Center;
                formato.LineAlignment = StringAlignment.Center;
                g.TextRenderingHint = TextRenderingHint.AntiAliasGridFit;
                g.DrawString(glifo.ToString(), f, pincel, new RectangleF(0, 0, tamanho, tamanho), formato);
            }
        }

        static void RedesenharIcones()
        {
            Color[] vagas = atual.Todas;
            icones.RemoveAll(delegate(IconeDoTema r) { return !r.Imagem.IsAlive; });
            foreach (IconeDoTema r in icones)
            {
                Bitmap b = r.Imagem.Target as Bitmap;
                if (b == null)
                    continue;
                try
                {
                    DesenharIcone(b, r.Glifo, vagas[r.Vaga], r.Tamanho);
                }
                catch (ArgumentException) { }
            }
        }

        public static GraphicsPath Arredondado(RectangleF r, float raio)
        {
            GraphicsPath caminho = new GraphicsPath();
            float d = raio * 2;
            caminho.AddArc(r.Left, r.Top, d, d, 180, 90);
            caminho.AddArc(r.Right - d, r.Top, d, d, 270, 90);
            caminho.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90);
            caminho.AddArc(r.Left, r.Bottom - d, d, d, 90, 90);
            caminho.CloseFigure();
            return caminho;
        }
    }

    class RenderizadorModerno : ToolStripProfessionalRenderer
    {
        public RenderizadorModerno()
        {
            RoundedEdges = false;
        }

        protected override void OnRenderToolStripBackground(ToolStripRenderEventArgs e)
        {
            using (SolidBrush fundo = new SolidBrush(Tema.Superficie))
                e.Graphics.FillRectangle(fundo, e.AffectedBounds);
        }

        protected override void OnRenderToolStripBorder(ToolStripRenderEventArgs e)
        {
            if (e.ToolStrip is ToolStripDropDown)
            {
                using (Pen caneta = new Pen(Tema.Borda))
                    e.Graphics.DrawRectangle(caneta, 0, 0, e.AffectedBounds.Width - 1, e.AffectedBounds.Height - 1);
                return;
            }
            int y = e.ToolStrip is StatusStrip ? 0 : e.AffectedBounds.Bottom - 1;
            using (Pen caneta = new Pen(Tema.Borda))
                e.Graphics.DrawLine(caneta, 0, y, e.AffectedBounds.Right, y);
        }

        protected override void OnRenderButtonBackground(ToolStripItemRenderEventArgs e)
        {
            ToolStripButton botao = e.Item as ToolStripButton;
            bool marcado = botao != null && botao.Checked;
            if (!e.Item.Selected && !e.Item.Pressed && !marcado)
                return;
            Color cor = marcado ? Tema.AcentoClaro : e.Item.Pressed ? Tema.Borda : Tema.Realce;
            e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
            using (GraphicsPath caminho = Tema.Arredondado(new RectangleF(1, 1, e.Item.Width - 2, e.Item.Height - 2), 5))
            using (SolidBrush fundo = new SolidBrush(cor))
                e.Graphics.FillPath(fundo, caminho);
        }

        protected override void OnRenderItemText(ToolStripItemTextRenderEventArgs e)
        {
            ToolStripButton botao = e.Item as ToolStripButton;
            if (!e.Item.Enabled)
                e.TextColor = Tema.TextoDesligado;
            else if (botao != null && botao.Checked)
                e.TextColor = Tema.Acento;
            else if (e.Item is ToolStripLabel && !(e.Item is ToolStripStatusLabel))
                e.TextColor = Tema.TextoSuave;
            else
                e.TextColor = Tema.Texto;
            base.OnRenderItemText(e);
        }

        // No tema escuro, o ícone de um botão desligado fica só mais apagado; o
        // cinza que o Windows faz some no fundo escuro.
        protected override void OnRenderItemImage(ToolStripItemImageRenderEventArgs e)
        {
            if (e.Item == null || e.Item.Enabled || e.Image == null || !Tema.Escuro)
            {
                base.OnRenderItemImage(e);
                return;
            }
            System.Drawing.Imaging.ColorMatrix matriz = new System.Drawing.Imaging.ColorMatrix();
            matriz.Matrix33 = 0.45f;
            using (System.Drawing.Imaging.ImageAttributes atributos = new System.Drawing.Imaging.ImageAttributes())
            {
                atributos.SetColorMatrix(matriz);
                Rectangle r = e.ImageRectangle;
                e.Graphics.DrawImage(e.Image, r, 0, 0, e.Image.Width, e.Image.Height, GraphicsUnit.Pixel, atributos);
            }
        }

        protected override void OnRenderSeparator(ToolStripSeparatorRenderEventArgs e)
        {
            using (Pen caneta = new Pen(Tema.Borda))
            {
                if (e.Vertical)
                {
                    int x = e.Item.Width / 2;
                    e.Graphics.DrawLine(caneta, x, 6, x, e.Item.Height - 6);
                }
                else
                {
                    int y = e.Item.Height / 2;
                    e.Graphics.DrawLine(caneta, 4, y, e.Item.Width - 4, y);
                }
            }
        }

        protected override void OnRenderImageMargin(ToolStripRenderEventArgs e)
        {
            using (SolidBrush fundo = new SolidBrush(Tema.Superficie))
                e.Graphics.FillRectangle(fundo, e.AffectedBounds);
        }

        protected override void OnRenderArrow(ToolStripArrowRenderEventArgs e)
        {
            e.ArrowColor = e.Item != null && !e.Item.Enabled ? Tema.TextoDesligado : Tema.Texto;
            base.OnRenderArrow(e);
        }

        protected override void OnRenderItemCheck(ToolStripItemImageRenderEventArgs e)
        {
            Rectangle r = e.ImageRectangle;
            r.Inflate(2, 2);
            e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
            using (GraphicsPath caminho = Tema.Arredondado(r, 3))
            using (SolidBrush fundo = new SolidBrush(Tema.AcentoClaro))
                e.Graphics.FillPath(fundo, caminho);
            using (Pen caneta = new Pen(Tema.Acento, 1.8f))
            {
                float x = r.Left, y = r.Top, w = r.Width, h = r.Height;
                e.Graphics.DrawLines(caneta, new PointF[]
                {
                    new PointF(x + w * 0.25f, y + h * 0.52f),
                    new PointF(x + w * 0.43f, y + h * 0.70f),
                    new PointF(x + w * 0.76f, y + h * 0.32f)
                });
            }
        }

        protected override void OnRenderMenuItemBackground(ToolStripItemRenderEventArgs e)
        {
            if (!e.Item.Selected)
                return;
            using (SolidBrush fundo = new SolidBrush(Tema.Realce))
                e.Graphics.FillRectangle(fundo, 2, 0, e.Item.Width - 4, e.Item.Height);
        }
    }
}
