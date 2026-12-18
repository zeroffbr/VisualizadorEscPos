using System;
using System.Drawing;
using System.Windows.Forms;

namespace VisualizadorEscPos
{
    abstract class Aba : Panel
    {
        protected readonly Visualizacao Visao = new Visualizacao();
        int colunas = 48;
        Modelo modelo = Modelo.Epson;
        float zoom = 1f;
        string situacao = "";
        bool novidade;

        public int Colunas { get { return colunas; } set { colunas = value; FormatoMudou(); } }
        public Modelo Modelo { get { return modelo; } set { modelo = value; FormatoMudou(); } }
        public float Zoom { get { return zoom; } set { zoom = value; } }
        public string Situacao { get { return situacao; } }
        public bool Novidade { get { return novidade; } set { novidade = value; } }

        public abstract string Titulo { get; }
        public abstract string Dica { get; }
        public abstract char Glifo { get; }
        public abstract void Carregar();
        public virtual bool Acompanhar { get { return true; } set { } }
        public virtual bool PermiteAcompanhar { get { return false; } }
        public virtual string PastaInicial { get { return null; } }
        public virtual string NomeSugerido { get { return "impressao"; } }
        // A impressão que está na tela, para comparar com outra; null se não há nenhuma.
        public virtual LadoComparacao LadoAtual { get { return null; } }

        public event EventHandler SituacaoMudou;
        public event EventHandler TituloMudou;
        public event Action<int> PedirZoom;

        protected Aba()
        {
            Dock = DockStyle.Fill;
            BackColor = Tema.Fundo;
            Visao.PedirZoom += delegate(int passo) { if (PedirZoom != null) PedirZoom(passo); };
            Logos.Mudou += LogosMudaram;
        }

        void LogosMudaram(object sender, EventArgs e)
        {
            if (!IsDisposed)
                Reinterpretar();
        }

        // Desenha de novo a impressão que está na tela, sem ler o arquivo outra vez
        // (por exemplo depois de escolher a imagem de um logotipo).
        public virtual void Reinterpretar()
        {
            Carregar();
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
                Logos.Mudou -= LogosMudaram;
            base.Dispose(disposing);
        }

        public void LigarArrastar(DragEventHandler aoArrastar, DragEventHandler aoSoltar)
        {
            foreach (Control c in Visao.AlvosDeArrastar)
            {
                c.AllowDrop = true;
                c.DragEnter += aoArrastar;
                c.DragDrop += aoSoltar;
            }
        }

        public bool MostrarComandos
        {
            get { return Visao.MostrarComandos; }
            set { Visao.MostrarComandos = value; }
        }

        protected void DefinirSituacao(string texto)
        {
            situacao = texto;
            if (SituacaoMudou != null)
                SituacaoMudou(this, EventArgs.Empty);
        }

        protected void AvisarTituloMudou()
        {
            if (TituloMudou != null)
                TituloMudou(this, EventArgs.Empty);
        }

        protected virtual void FormatoMudou()
        {
        }

        public void AplicarZoom(float novoZoom)
        {
            zoom = novoZoom;
            Visao.AplicarZoom(novoZoom);
        }

        public bool Gravar(string destino, FormatoSaida formato)
        {
            if (formato == FormatoSaida.Pdf)
            {
                if (!Visao.GravarPdf(destino, Titulo))
                    return false;
                DefinirSituacao("PDF salvo em " + destino);
                return true;
            }
            if (formato == FormatoSaida.Texto)
            {
                if (!Visao.GravarTexto(destino))
                    return false;
                DefinirSituacao("Texto salvo em " + destino);
                return true;
            }
            using (Bitmap imagem = Visao.GerarImagem())
            {
                if (imagem == null)
                    return false;
                imagem.Save(destino, System.Drawing.Imaging.ImageFormat.Png);
            }
            DefinirSituacao("Imagem salva em " + destino);
            return true;
        }
    }
}
