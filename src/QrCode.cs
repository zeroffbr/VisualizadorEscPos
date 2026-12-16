using System;
using System.Collections.Generic;

namespace VisualizadorEscPos
{
    static class QrCode
    {
        static readonly int[,] EccPorBloco =
        {
            { -1, 7, 10, 15, 20, 26, 18, 20, 24, 30, 18, 20, 24, 26, 30, 22, 24, 28, 30, 28, 28, 28, 28, 30, 30, 26, 28, 30, 30, 30, 30, 30, 30, 30, 30, 30, 30, 30, 30, 30, 30 },
            { -1, 10, 16, 26, 18, 24, 16, 18, 22, 22, 26, 30, 22, 22, 24, 24, 28, 28, 26, 26, 26, 26, 28, 28, 28, 28, 28, 28, 28, 28, 28, 28, 28, 28, 28, 28, 28, 28, 28, 28, 28 },
            { -1, 13, 22, 18, 26, 18, 24, 18, 22, 20, 24, 28, 26, 24, 20, 30, 24, 28, 28, 26, 30, 28, 30, 30, 30, 30, 28, 30, 30, 30, 30, 30, 30, 30, 30, 30, 30, 30, 30, 30, 30 },
            { -1, 17, 28, 22, 16, 22, 28, 26, 26, 24, 28, 24, 28, 22, 24, 24, 30, 28, 28, 26, 28, 30, 24, 30, 30, 30, 30, 30, 30, 30, 30, 30, 30, 30, 30, 30, 30, 30, 30, 30, 30 }
        };

        static readonly int[,] Blocos =
        {
            { -1, 1, 1, 1, 1, 1, 2, 2, 2, 2, 4, 4, 4, 4, 4, 6, 6, 6, 6, 7, 8, 8, 9, 9, 10, 12, 12, 12, 13, 14, 15, 16, 17, 18, 19, 19, 20, 21, 22, 24, 25 },
            { -1, 1, 1, 1, 2, 2, 4, 4, 4, 5, 5, 5, 8, 9, 9, 10, 10, 11, 13, 14, 16, 17, 17, 18, 20, 21, 23, 25, 26, 28, 29, 31, 33, 35, 37, 38, 40, 43, 45, 47, 49 },
            { -1, 1, 1, 2, 2, 4, 4, 6, 6, 8, 8, 8, 10, 12, 16, 12, 17, 16, 18, 21, 20, 23, 23, 25, 27, 29, 34, 34, 35, 38, 40, 43, 45, 48, 51, 53, 56, 59, 62, 65, 68 },
            { -1, 1, 1, 2, 4, 4, 4, 5, 6, 8, 8, 11, 11, 16, 16, 18, 16, 19, 21, 25, 25, 25, 34, 30, 32, 35, 37, 40, 42, 45, 48, 51, 54, 57, 60, 63, 66, 70, 74, 77, 81 }
        };

        static readonly int[] BitsFormato = { 1, 0, 3, 2 };

        public static bool[,] Gerar(byte[] dados, int nivel)
        {
            nivel = Math.Max(0, Math.Min(3, nivel));
            int versao = 1;
            int bitsUsados = 0;
            for (; versao <= 40; versao++)
            {
                int bitsContagem = versao <= 9 ? 8 : 16;
                bitsUsados = 4 + bitsContagem + dados.Length * 8;
                if (bitsUsados <= PalavrasDados(versao, nivel) * 8)
                    break;
            }
            if (versao > 40)
                return null;

            List<bool> bits = new List<bool>();
            Anexar(bits, 4, 4);
            Anexar(bits, dados.Length, versao <= 9 ? 8 : 16);
            foreach (byte b in dados)
                Anexar(bits, b, 8);
            int capacidade = PalavrasDados(versao, nivel) * 8;
            Anexar(bits, 0, Math.Min(4, capacidade - bits.Count));
            Anexar(bits, 0, (8 - bits.Count % 8) % 8);
            for (int pad = 0xEC; bits.Count < capacidade; pad ^= 0xEC ^ 0x11)
                Anexar(bits, pad, 8);

            byte[] palavras = new byte[bits.Count / 8];
            for (int i = 0; i < bits.Count; i++)
                if (bits[i]) palavras[i >> 3] |= (byte)(1 << (7 - (i & 7)));

            Matriz m = new Matriz(versao);
            m.DesenharFuncoes(nivel);
            m.DesenharDados(ComCorrecao(palavras, versao, nivel));
            m.EscolherMascara(nivel);
            return m.Modulos;
        }

        static void Anexar(List<bool> bits, int valor, int quantidade)
        {
            for (int i = quantidade - 1; i >= 0; i--)
                bits.Add(((valor >> i) & 1) != 0);
        }

        static int ModulosDados(int versao)
        {
            int r = (16 * versao + 128) * versao + 64;
            if (versao >= 2)
            {
                int alinhamentos = versao / 7 + 2;
                r -= (25 * alinhamentos - 10) * alinhamentos - 55;
                if (versao >= 7)
                    r -= 36;
            }
            return r;
        }

        static int PalavrasDados(int versao, int nivel)
        {
            return ModulosDados(versao) / 8 - EccPorBloco[nivel, versao] * Blocos[nivel, versao];
        }

        static byte[] ComCorrecao(byte[] dados, int versao, int nivel)
        {
            int numBlocos = Blocos[nivel, versao];
            int eccBloco = EccPorBloco[nivel, versao];
            int total = ModulosDados(versao) / 8;
            int curtos = numBlocos - total % numBlocos;
            int tamCurto = total / numBlocos;

            byte[] divisor = Divisor(eccBloco);
            List<byte[]> blocos = new List<byte[]>();
            for (int i = 0, k = 0; i < numBlocos; i++)
            {
                int tamDados = tamCurto - eccBloco + (i < curtos ? 0 : 1);
                byte[] parte = new byte[tamDados];
                Array.Copy(dados, k, parte, 0, tamDados);
                k += tamDados;
                byte[] ecc = Resto(parte, divisor);
                byte[] bloco = new byte[tamCurto + 1];
                Array.Copy(parte, 0, bloco, 0, tamDados);
                Array.Copy(ecc, 0, bloco, tamCurto + 1 - eccBloco, eccBloco);
                blocos.Add(bloco);
            }

            byte[] r = new byte[total];
            int p = 0;
            for (int i = 0; i < tamCurto + 1; i++)
                for (int j = 0; j < numBlocos; j++)
                    if (i != tamCurto - eccBloco || j >= curtos)
                        r[p++] = blocos[j][i];
            return r;
        }

        static int Multiplicar(int x, int y)
        {
            int z = 0;
            for (int i = 7; i >= 0; i--)
            {
                z = (z << 1) ^ ((z >> 7) * 0x11D);
                z ^= ((y >> i) & 1) * x;
            }
            return z;
        }

        static byte[] Divisor(int grau)
        {
            byte[] r = new byte[grau];
            r[grau - 1] = 1;
            int raiz = 1;
            for (int i = 0; i < grau; i++)
            {
                for (int j = 0; j < grau; j++)
                {
                    r[j] = (byte)Multiplicar(r[j], raiz);
                    if (j + 1 < grau)
                        r[j] ^= r[j + 1];
                }
                raiz = Multiplicar(raiz, 0x02);
            }
            return r;
        }

        static byte[] Resto(byte[] dados, byte[] divisor)
        {
            byte[] r = new byte[divisor.Length];
            foreach (byte b in dados)
            {
                int fator = b ^ r[0];
                Array.Copy(r, 1, r, 0, r.Length - 1);
                r[r.Length - 1] = 0;
                for (int i = 0; i < r.Length; i++)
                    r[i] ^= (byte)Multiplicar(divisor[i], fator);
            }
            return r;
        }

        class Matriz
        {
            public readonly bool[,] Modulos;
            readonly bool[,] funcao;
            readonly int tamanho;
            readonly int versao;

            public Matriz(int v)
            {
                versao = v;
                tamanho = v * 4 + 17;
                Modulos = new bool[tamanho, tamanho];
                funcao = new bool[tamanho, tamanho];
            }

            void Definir(int x, int y, bool escuro)
            {
                Modulos[x, y] = escuro;
                funcao[x, y] = true;
            }

            public void DesenharFuncoes(int nivel)
            {
                for (int i = 0; i < tamanho; i++)
                {
                    Definir(6, i, i % 2 == 0);
                    Definir(i, 6, i % 2 == 0);
                }
                Localizador(3, 3);
                Localizador(tamanho - 4, 3);
                Localizador(3, tamanho - 4);

                int[] pos = PosicoesAlinhamento();
                int n = pos.Length;
                for (int i = 0; i < n; i++)
                    for (int j = 0; j < n; j++)
                        if (!(i == 0 && j == 0 || i == 0 && j == n - 1 || i == n - 1 && j == 0))
                            Alinhamento(pos[i], pos[j]);

                Formato(nivel, 0);
                Versao();
            }

            void Localizador(int x, int y)
            {
                for (int dy = -4; dy <= 4; dy++)
                    for (int dx = -4; dx <= 4; dx++)
                    {
                        int d = Math.Max(Math.Abs(dx), Math.Abs(dy));
                        int xx = x + dx, yy = y + dy;
                        if (xx >= 0 && xx < tamanho && yy >= 0 && yy < tamanho)
                            Definir(xx, yy, d != 2 && d != 4);
                    }
            }

            void Alinhamento(int x, int y)
            {
                for (int dy = -2; dy <= 2; dy++)
                    for (int dx = -2; dx <= 2; dx++)
                        Definir(x + dx, y + dy, Math.Max(Math.Abs(dx), Math.Abs(dy)) != 1);
            }

            int[] PosicoesAlinhamento()
            {
                if (versao == 1)
                    return new int[0];
                int n = versao / 7 + 2;
                int passo = versao == 32 ? 26 : (versao * 4 + n * 2 + 1) / (n * 2 - 2) * 2;
                int[] r = new int[n];
                r[0] = 6;
                for (int i = n - 1, p = tamanho - 7; i >= 1; i--, p -= passo)
                    r[i] = p;
                return r;
            }

            public void Formato(int nivel, int mascara)
            {
                int dados = BitsFormato[nivel] << 3 | mascara;
                int resto = dados;
                for (int i = 0; i < 10; i++)
                    resto = (resto << 1) ^ ((resto >> 9) * 0x537);
                int bits = (dados << 10 | resto) ^ 0x5412;

                for (int i = 0; i <= 5; i++)
                    Definir(8, i, Bit(bits, i));
                Definir(8, 7, Bit(bits, 6));
                Definir(8, 8, Bit(bits, 7));
                Definir(7, 8, Bit(bits, 8));
                for (int i = 9; i < 15; i++)
                    Definir(14 - i, 8, Bit(bits, i));
                for (int i = 0; i < 8; i++)
                    Definir(tamanho - 1 - i, 8, Bit(bits, i));
                for (int i = 8; i < 15; i++)
                    Definir(8, tamanho - 15 + i, Bit(bits, i));
                Definir(8, tamanho - 8, true);
            }

            void Versao()
            {
                if (versao < 7)
                    return;
                int resto = versao;
                for (int i = 0; i < 12; i++)
                    resto = (resto << 1) ^ ((resto >> 11) * 0x1F25);
                int bits = versao << 12 | resto;
                for (int i = 0; i < 18; i++)
                {
                    bool b = Bit(bits, i);
                    int a = tamanho - 11 + i % 3;
                    int c = i / 3;
                    Definir(a, c, b);
                    Definir(c, a, b);
                }
            }

            static bool Bit(int x, int i)
            {
                return ((x >> i) & 1) != 0;
            }

            public void DesenharDados(byte[] dados)
            {
                int i = 0;
                for (int direita = tamanho - 1; direita >= 1; direita -= 2)
                {
                    if (direita == 6)
                        direita = 5;
                    for (int vert = 0; vert < tamanho; vert++)
                        for (int j = 0; j < 2; j++)
                        {
                            int x = direita - j;
                            bool subindo = ((direita + 1) & 2) == 0;
                            int y = subindo ? tamanho - 1 - vert : vert;
                            if (!funcao[x, y] && i < dados.Length * 8)
                            {
                                Modulos[x, y] = Bit(dados[i >> 3], 7 - (i & 7));
                                i++;
                            }
                        }
                }
            }

            void AplicarMascara(int mascara)
            {
                for (int y = 0; y < tamanho; y++)
                    for (int x = 0; x < tamanho; x++)
                    {
                        if (funcao[x, y])
                            continue;
                        bool inverter;
                        switch (mascara)
                        {
                            case 0: inverter = (x + y) % 2 == 0; break;
                            case 1: inverter = y % 2 == 0; break;
                            case 2: inverter = x % 3 == 0; break;
                            case 3: inverter = (x + y) % 3 == 0; break;
                            case 4: inverter = (x / 3 + y / 2) % 2 == 0; break;
                            case 5: inverter = x * y % 2 + x * y % 3 == 0; break;
                            case 6: inverter = (x * y % 2 + x * y % 3) % 2 == 0; break;
                            default: inverter = ((x + y) % 2 + x * y % 3) % 2 == 0; break;
                        }
                        if (inverter)
                            Modulos[x, y] = !Modulos[x, y];
                    }
            }

            public void EscolherMascara(int nivel)
            {
                int melhor = 0;
                long menor = long.MaxValue;
                for (int k = 0; k < 8; k++)
                {
                    AplicarMascara(k);
                    Formato(nivel, k);
                    long p = Penalidade();
                    if (p < menor)
                    {
                        menor = p;
                        melhor = k;
                    }
                    AplicarMascara(k);
                }
                AplicarMascara(melhor);
                Formato(nivel, melhor);
            }

            long Penalidade()
            {
                long r = 0;
                for (int y = 0; y < tamanho; y++)
                {
                    int seq = 1;
                    for (int x = 1; x < tamanho; x++)
                    {
                        if (Modulos[x, y] == Modulos[x - 1, y]) { seq++; if (seq == 5) r += 3; else if (seq > 5) r++; }
                        else seq = 1;
                    }
                }
                for (int x = 0; x < tamanho; x++)
                {
                    int seq = 1;
                    for (int y = 1; y < tamanho; y++)
                    {
                        if (Modulos[x, y] == Modulos[x, y - 1]) { seq++; if (seq == 5) r += 3; else if (seq > 5) r++; }
                        else seq = 1;
                    }
                }
                int escuros = 0;
                for (int y = 0; y < tamanho; y++)
                    for (int x = 0; x < tamanho; x++)
                    {
                        if (Modulos[x, y]) escuros++;
                        if (x + 1 < tamanho && y + 1 < tamanho)
                        {
                            bool c = Modulos[x, y];
                            if (c == Modulos[x + 1, y] && c == Modulos[x, y + 1] && c == Modulos[x + 1, y + 1])
                                r += 3;
                        }
                    }
                int total = tamanho * tamanho;
                int k = (Math.Abs(escuros * 20 - total * 10) + total - 1) / total - 1;
                r += Math.Max(0, k) * 10;
                return r;
            }
        }
    }
}
