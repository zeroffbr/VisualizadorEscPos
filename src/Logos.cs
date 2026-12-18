using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.IO;
using System.Runtime.InteropServices;

namespace VisualizadorEscPos
{
    // Imagens escolhidas para aparecer no lugar dos logotipos gravados na memória da
    // impressora. Cada logotipo tem a sua (FS p 1 é "fs1"; GS ( L com os códigos 32 e
    // 32 é "gs2020"), guardada no config.ini como logo.fs1=C:\caminho\logo.png.
    static class Logos
    {
        const int AlturaMaxima = 2000;
        static readonly object trava = new object();
        static readonly Dictionary<string, bool[,]> cache = new Dictionary<string, bool[,]>();

        // Avisa as abas para desenharem de novo quando uma imagem muda.
        public static event EventHandler Mudou;

        static string Chave(string logo)
        {
            return "logo." + logo;
        }

        public static string Caminho(string logo)
        {
            return Config.Texto(Chave(logo), "");
        }

        public static void Definir(string logo, string caminho)
        {
            Config.Gravar(Chave(logo), caminho);
            AvisarMudanca();
        }

        public static void Tirar(string logo)
        {
            Config.Remover(Chave(logo));
            AvisarMudanca();
        }

        static void AvisarMudanca()
        {
            lock (trava)
                cache.Clear();
            if (Mudou != null)
                Mudou(null, EventArgs.Empty);
        }

        // Abre a imagem só para conferir se o Windows consegue ler. Devolve o erro, ou null.
        public static string Conferir(string caminho)
        {
            try
            {
                using (Bitmap b = Abrir(caminho))
                    return b.Width > 0 && b.Height > 0 ? null : "a imagem está vazia";
            }
            catch (Exception ex)
            {
                return ex.Message;
            }
        }

        static Bitmap Abrir(string caminho)
        {
            // Lê os bytes antes, para não deixar o arquivo preso enquanto o programa está aberto.
            using (MemoryStream ms = new MemoryStream(File.ReadAllBytes(caminho)))
            using (Image img = Image.FromStream(ms))
                return new Bitmap(img);
        }

        // Os pontos da imagem do logotipo, já em preto e branco, com a escala do comando
        // (largura e altura dupla) e sem passar da largura do papel. Devolve null quando
        // não há imagem escolhida; falha diz por que uma imagem escolhida não abriu.
        public static bool[,] Imagem(string logo, int escalaX, int escalaY, int larguraPapel, out string falha)
        {
            falha = null;
            string caminho = Caminho(logo);
            if (caminho.Length == 0)
                return null;
            DateTime alterado;
            try
            {
                if (!File.Exists(caminho))
                {
                    falha = "imagem não encontrada (" + Path.GetFileName(caminho) + ")";
                    return null;
                }
                alterado = File.GetLastWriteTimeUtc(caminho);
            }
            catch (Exception ex)
            {
                falha = ex.Message;
                return null;
            }

            string chaveCache = caminho + "|" + alterado.Ticks + "|" + escalaX + "|" + escalaY + "|" + larguraPapel;
            lock (trava)
            {
                bool[,] pronto;
                if (cache.TryGetValue(chaveCache, out pronto))
                    return pronto;
            }

            bool[,] pontos;
            try
            {
                using (Bitmap original = Abrir(caminho))
                    pontos = Converter(original, escalaX, escalaY, larguraPapel);
            }
            catch (Exception ex)
            {
                falha = "não deu para abrir a imagem (" + ex.Message + ")";
                return null;
            }

            lock (trava)
            {
                if (cache.Count > 32)
                    cache.Clear();
                cache[chaveCache] = pontos;
            }
            return pontos;
        }

        // Um pixel da imagem vira um ponto da impressora (203 pontos por polegada), como
        // no programa que grava o logotipo, e a escala do comando repete cada ponto.
        // Se o resultado passa da largura do papel, a imagem original é reduzida uma vez
        // só, direto para o tamanho final, e só depois vira preto e branco; assim letras
        // pequenas continuam legíveis, em vez de virar pontinhos. O que é transparente
        // fica branco; cada pixel fica preto quando é mais escuro que o cinza do meio,
        // porque a térmica só faz preto ou nada.
        static bool[,] Converter(Bitmap original, int escalaX, int escalaY, int larguraPapel)
        {
            int finalX = original.Width * escalaX;
            int finalY = original.Height * escalaY;
            int limite = Math.Max(8, larguraPapel);
            if (finalX > limite)
            {
                finalY = Math.Max(1, (int)Math.Round((double)finalY * limite / finalX));
                finalX = limite;
            }
            if (finalY > AlturaMaxima)
            {
                finalX = Math.Max(1, (int)Math.Round((double)finalX * AlturaMaxima / finalY));
                finalY = AlturaMaxima;
            }

            // Sem redução, desenha no tamanho original e repete os pontos, como a impressora.
            // Com redução, desenha direto no tamanho final e não repete nada.
            bool inteira = finalX == original.Width * escalaX && finalY == original.Height * escalaY;
            int repeteX = inteira ? escalaX : 1;
            int repeteY = inteira ? escalaY : 1;
            int largura = inteira ? original.Width : finalX;
            int altura = inteira ? original.Height : finalY;

            int[] pixels = new int[largura * altura];
            using (Bitmap tela = new Bitmap(largura, altura, PixelFormat.Format32bppArgb))
            {
                using (Graphics g = Graphics.FromImage(tela))
                {
                    g.Clear(Color.White);
                    g.InterpolationMode = inteira ? InterpolationMode.NearestNeighbor : InterpolationMode.HighQualityBicubic;
                    g.PixelOffsetMode = PixelOffsetMode.Half;
                    g.CompositingMode = CompositingMode.SourceOver;
                    g.DrawImage(original, new Rectangle(0, 0, largura, altura));
                }
                BitmapData dados = tela.LockBits(new Rectangle(0, 0, largura, altura), ImageLockMode.ReadOnly, PixelFormat.Format32bppArgb);
                try
                {
                    for (int y = 0; y < altura; y++)
                        Marshal.Copy(new IntPtr(dados.Scan0.ToInt64() + (long)y * dados.Stride), pixels, y * largura, largura);
                }
                finally
                {
                    tela.UnlockBits(dados);
                }
            }

            bool[,] pontos = new bool[largura * repeteX, altura * repeteY];
            for (int y = 0; y < altura; y++)
                for (int x = 0; x < largura; x++)
                {
                    int c = pixels[y * largura + x];
                    int r = (c >> 16) & 0xFF, gr = (c >> 8) & 0xFF, b = c & 0xFF;
                    if (r * 299 + gr * 587 + b * 114 >= 128000)
                        continue;
                    for (int i = 0; i < repeteX; i++)
                        for (int j = 0; j < repeteY; j++)
                            pontos[x * repeteX + i, y * repeteY + j] = true;
                }
            return pontos;
        }
    }
}
