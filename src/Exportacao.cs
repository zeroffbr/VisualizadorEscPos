using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Imaging;
using System.Globalization;
using System.IO;
using System.IO.Compression;
using System.Text;

namespace VisualizadorEscPos
{
    enum FormatoSaida { Png, Pdf, Texto }

    static class Exportacao
    {
        // Cada ponto da impressora vira 1/203 de polegada no PDF, a resolução das
        // térmicas comuns. Assim o papel de 48 colunas sai com uns 76 mm de largura.
        const float PontosPdfPorPonto = 72f / 203f;
        const float EscalaPdf = 2f;
        const int AlturaMaximaPagina = 6000;

        public static FormatoSaida? FormatoPelaExtensao(string caminho)
        {
            switch (Path.GetExtension(caminho).ToLowerInvariant())
            {
                case ".png": return FormatoSaida.Png;
                case ".pdf": return FormatoSaida.Pdf;
                case ".txt": return FormatoSaida.Texto;
                default: return null;
            }
        }

        public static string Extensao(FormatoSaida formato)
        {
            return formato == FormatoSaida.Pdf ? ".pdf" : formato == FormatoSaida.Texto ? ".txt" : ".png";
        }

        // Texto

        public static string Texto(List<Linha> linhas, int colunas)
        {
            StringBuilder sb = new StringBuilder();
            foreach (Linha l in linhas)
            {
                string linha;
                if (l.Tipo == TipoLinha.Corte)
                    linha = Corte(l.Aviso, colunas);
                else if (l.Tipo == TipoLinha.Aviso)
                    linha = Alinhar(l.Aviso, l.Alinhamento, 0, colunas);
                else if (l.Tipo == TipoLinha.Imagem)
                    linha = Alinhar(l.Descricao ?? "[imagem]", l.Alinhamento, 0, colunas);
                else
                    linha = LinhaDeTexto(l, colunas);
                sb.Append(linha.TrimEnd()).Append("\r\n");
            }
            return sb.ToString();
        }

        static string LinhaDeTexto(Linha l, int colunas)
        {
            StringBuilder texto = new StringBuilder();
            foreach (Trecho t in l.Trechos)
                texto.Append(t.Texto.ToString());
            string s = texto.ToString();
            if (l.LarguraReferencia > 0)
            {
                // Número embaixo ou em cima do código de barras: centralizado na largura das barras.
                int areaUtil = colunas * 12;
                float bloco = PainelCupom.PosicaoBloco(l.LarguraReferencia, areaUtil, l.Alinhamento, l.Recuo) / 12f;
                float meio = Math.Max(0, (l.LarguraReferencia / 12f - s.Length) / 2f);
                return new string(' ', (int)Math.Round(bloco + meio)) + s;
            }
            return Alinhar(s, l.Alinhamento, l.Recuo / 12, colunas);
        }

        static string Alinhar(string s, int alinhamento, int recuo, int colunas)
        {
            int espacos;
            if (alinhamento == 1)
                espacos = (colunas - s.Length) / 2;
            else if (alinhamento == 2)
                espacos = colunas - s.Length;
            else
                espacos = recuo;
            return espacos > 0 ? new string(' ', espacos) + s : s;
        }

        static string Corte(string texto, int colunas)
        {
            string meio = " " + texto + " ";
            int antes = Math.Max(3, (colunas - meio.Length) / 2);
            int depois = Math.Max(3, colunas - meio.Length - antes);
            return new string('-', antes) + meio + new string('-', depois);
        }

        public static void GravarTexto(string destino, List<Linha> linhas, int colunas)
        {
            File.WriteAllText(destino, Texto(linhas, colunas), new UTF8Encoding(true));
        }

        // PDF: cada página é a imagem da prévia, sem compressão com perda.
        // Um cupom vira uma página da altura dele; quebra depois de cada corte
        // e quando passa de uns 75 cm.

        public static void GravarPdf(string destino, string titulo, PainelCupom painel)
        {
            List<int> limites = painel.Paginas(AlturaMaximaPagina);
            int paginas = limites.Count - 1;
            float larguraPdf = painel.LarguraPapel * PontosPdfPorPonto;

            using (FileStream arquivo = new FileStream(destino, FileMode.Create, FileAccess.Write))
            {
                EscritorPdf pdf = new EscritorPdf(arquivo);
                pdf.Escrever("%PDF-1.4\n%\u00e2\u00e3\u00cf\u00d3\n");

                // 1 catálogo, 2 páginas, 3 informações; cada página usa 3 objetos.
                pdf.Objeto(1, "<< /Type /Catalog /Pages 2 0 R >>");
                StringBuilder filhas = new StringBuilder();
                for (int i = 0; i < paginas; i++)
                    filhas.Append(4 + i * 3).Append(" 0 R ");
                pdf.Objeto(2, "<< /Type /Pages /Kids [ " + filhas + "] /Count " + paginas + " >>");
                pdf.Objeto(3, "<< /Title " + TextoPdf(titulo) + " /Producer " + TextoPdf("Visualizador ESC/POS")
                    + " /CreationDate (D:" + DateTime.Now.ToString("yyyyMMddHHmmss", CultureInfo.InvariantCulture) + ") >>");

                for (int i = 0; i < paginas; i++)
                {
                    int inicio = limites[i];
                    int fim = limites[i + 1];
                    int pagina = 4 + i * 3;
                    int largura, altura;
                    byte[] pixels;
                    bool cinza;
                    using (Bitmap imagem = painel.GerarFaixa(inicio, fim, EscalaPdf))
                    {
                        largura = imagem.Width;
                        altura = imagem.Height;
                        pixels = Comprimir(Pixels(imagem, out cinza));
                    }
                    float alturaPdf = altura / EscalaPdf * PontosPdfPorPonto;
                    string desenho = "q " + Numero(larguraPdf) + " 0 0 " + Numero(alturaPdf) + " 0 0 cm /Im0 Do Q\n";

                    pdf.Objeto(pagina, "<< /Type /Page /Parent 2 0 R /MediaBox [0 0 " + Numero(larguraPdf) + " " + Numero(alturaPdf)
                        + "] /Resources << /XObject << /Im0 " + (pagina + 2) + " 0 R >> >> /Contents " + (pagina + 1) + " 0 R >>");
                    pdf.Fluxo(pagina + 1, "", Encoding.ASCII.GetBytes(desenho));
                    pdf.Fluxo(pagina + 2, "/Type /XObject /Subtype /Image /Width " + largura + " /Height " + altura
                        + " /ColorSpace " + (cinza ? "/DeviceGray" : "/DeviceRGB") + " /BitsPerComponent 8 /Filter /FlateDecode", pixels);
                }

                pdf.Fechar(3 + paginas * 3, 1, 3);
            }
        }

        // Em RGB; se não houver cor nenhuma (o caso comum), em tons de cinza, que fica com a metade do tamanho.
        static byte[] Pixels(Bitmap imagem, out bool cinza)
        {
            int largura = imagem.Width, altura = imagem.Height;
            BitmapData dados = imagem.LockBits(new Rectangle(0, 0, largura, altura), ImageLockMode.ReadOnly, PixelFormat.Format24bppRgb);
            try
            {
                byte[] linha = new byte[Math.Abs(dados.Stride)];
                byte[] rgb = new byte[largura * altura * 3];
                cinza = true;
                for (int y = 0; y < altura; y++)
                {
                    System.Runtime.InteropServices.Marshal.Copy(new IntPtr(dados.Scan0.ToInt64() + (long)y * dados.Stride), linha, 0, linha.Length);
                    int o = y * largura * 3;
                    for (int x = 0; x < largura; x++)
                    {
                        rgb[o + x * 3] = linha[x * 3 + 2];
                        rgb[o + x * 3 + 1] = linha[x * 3 + 1];
                        rgb[o + x * 3 + 2] = linha[x * 3];
                        if (cinza && (linha[x * 3] != linha[x * 3 + 1] || linha[x * 3] != linha[x * 3 + 2]))
                            cinza = false;
                    }
                }
                if (!cinza)
                    return rgb;
                byte[] tons = new byte[largura * altura];
                for (int i = 0; i < tons.Length; i++)
                    tons[i] = rgb[i * 3];
                return tons;
            }
            finally
            {
                imagem.UnlockBits(dados);
            }
        }

        // O FlateDecode do PDF espera o formato zlib: cabeçalho, deflate e Adler-32.
        static byte[] Comprimir(byte[] dados)
        {
            using (MemoryStream saida = new MemoryStream())
            {
                saida.WriteByte(0x78);
                saida.WriteByte(0x9C);
                using (DeflateStream deflate = new DeflateStream(saida, CompressionMode.Compress, true))
                    deflate.Write(dados, 0, dados.Length);
                uint a = 1, b = 0;
                for (int i = 0; i < dados.Length; )
                {
                    int bloco = Math.Min(5552, dados.Length - i);
                    for (int fim = i + bloco; i < fim; i++)
                    {
                        a += dados[i];
                        b += a;
                    }
                    a %= 65521;
                    b %= 65521;
                }
                uint adler = (b << 16) | a;
                saida.WriteByte((byte)(adler >> 24));
                saida.WriteByte((byte)(adler >> 16));
                saida.WriteByte((byte)(adler >> 8));
                saida.WriteByte((byte)adler);
                return saida.ToArray();
            }
        }

        static string Numero(float valor)
        {
            return valor.ToString("0.###", CultureInfo.InvariantCulture);
        }

        // Texto em UTF-16 com BOM, em hexadecimal, para acentos no título.
        static string TextoPdf(string texto)
        {
            StringBuilder sb = new StringBuilder("<FEFF");
            foreach (char c in texto ?? "")
                sb.Append(((int)c).ToString("X4"));
            return sb.Append('>').ToString();
        }

        class EscritorPdf
        {
            readonly Stream saida;
            readonly Dictionary<int, long> posicoes = new Dictionary<int, long>();

            public EscritorPdf(Stream saida)
            {
                this.saida = saida;
            }

            public void Escrever(string texto)
            {
                byte[] bytes = Encoding.GetEncoding(28591).GetBytes(texto);
                saida.Write(bytes, 0, bytes.Length);
            }

            public void Objeto(int numero, string conteudo)
            {
                posicoes[numero] = saida.Position;
                Escrever(numero + " 0 obj\n" + conteudo + "\nendobj\n");
            }

            public void Fluxo(int numero, string dicionario, byte[] dados)
            {
                posicoes[numero] = saida.Position;
                Escrever(numero + " 0 obj\n<< " + dicionario + " /Length " + dados.Length + " >>\nstream\n");
                saida.Write(dados, 0, dados.Length);
                Escrever("\nendstream\nendobj\n");
            }

            public void Fechar(int ultimo, int raiz, int informacoes)
            {
                long xref = saida.Position;
                StringBuilder sb = new StringBuilder();
                sb.Append("xref\n0 ").Append(ultimo + 1).Append('\n');
                sb.Append("0000000000 65535 f \n");
                for (int i = 1; i <= ultimo; i++)
                    sb.Append(posicoes[i].ToString("D10", CultureInfo.InvariantCulture)).Append(" 00000 n \n");
                sb.Append("trailer\n<< /Size ").Append(ultimo + 1).Append(" /Root ").Append(raiz).Append(" 0 R /Info ")
                    .Append(informacoes).Append(" 0 R >>\nstartxref\n").Append(xref).Append("\n%%EOF\n");
                Escrever(sb.ToString());
            }
        }
    }
}
