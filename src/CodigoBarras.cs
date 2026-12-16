using System;
using System.Collections.Generic;
using System.Text;

namespace VisualizadorEscPos
{
    static class CodigoBarras
    {
        static readonly string[] Padroes128 =
        {
            "212222", "222122", "222221", "121223", "121322", "131222", "122213", "122312", "132212", "221213",
            "221312", "231212", "112232", "122132", "122231", "113222", "123122", "123221", "223211", "221132",
            "221231", "213212", "223112", "312131", "311222", "321122", "321221", "312212", "322112", "322211",
            "212123", "212321", "232121", "111323", "131123", "131321", "112313", "132113", "132311", "211313",
            "231113", "231311", "112133", "112331", "132131", "113123", "113321", "133121", "313121", "211331",
            "231131", "213113", "213311", "213131", "311123", "311321", "331121", "312113", "312311", "332111",
            "314111", "221411", "431111", "111224", "111422", "121124", "121421", "141122", "141221", "112214",
            "112412", "122114", "122411", "142112", "142211", "241211", "221114", "413111", "241112", "134111",
            "111242", "121142", "121241", "114212", "124112", "124211", "411212", "421112", "421211", "212141",
            "214121", "412121", "111143", "111341", "131141", "114113", "114311", "411113", "411311", "113141",
            "114131", "311141", "411131", "211412", "211214", "211232", "2331112"
        };

        static readonly string[] EanL = { "0001101", "0011001", "0010011", "0111101", "0100011", "0110001", "0101111", "0111011", "0110111", "0001011" };
        static readonly string[] EanParidade = { "LLLLLL", "LLGLGG", "LLGGLG", "LLGGGL", "LGLLGG", "LGGLLG", "LGGGLL", "LGLGLG", "LGLGGL", "LGGLGL" };
        static readonly string[] Itf = { "nnwwn", "wnnnw", "nwnnw", "wwnnn", "nnwnw", "wnwnn", "nwwnn", "nnnww", "wnnwn", "nwnwn" };

        public static bool[] Code128(byte[] dados, out string legenda)
        {
            StringBuilder texto = new StringBuilder();
            List<int> valores = new List<int>();
            int i = 0;
            char conjunto;

            if (dados.Length >= 2 && dados[0] == '{' && (dados[1] == 'A' || dados[1] == 'B' || dados[1] == 'C'))
            {
                conjunto = (char)dados[1];
                i = 2;
            }
            else
            {
                bool soDigitos = dados.Length >= 2 && dados.Length % 2 == 0;
                foreach (byte b in dados)
                    if (b < '0' || b > '9') soDigitos = false;
                conjunto = soDigitos ? 'C' : 'B';
            }
            valores.Add(conjunto == 'A' ? 103 : conjunto == 'B' ? 104 : 105);

            while (i < dados.Length)
            {
                byte b = dados[i];
                if (b == '{' && i + 1 < dados.Length && dados[i + 1] != '{')
                {
                    char cmd = (char)dados[i + 1];
                    i += 2;
                    switch (cmd)
                    {
                        case 'A': valores.Add(101); conjunto = 'A'; break;
                        case 'B': valores.Add(100); conjunto = 'B'; break;
                        case 'C': valores.Add(99); conjunto = 'C'; break;
                        case 'S': valores.Add(98); break;
                        case '1': valores.Add(102); break;
                        case '2': valores.Add(97); break;
                        case '3': valores.Add(96); break;
                        case '4': valores.Add(conjunto == 'A' ? 101 : 100); break;
                    }
                    continue;
                }
                if (b == '{')
                    i++;

                if (conjunto == 'C')
                {
                    if (i + 1 >= dados.Length || !Digito(dados[i]) || !Digito(dados[i + 1]))
                    {
                        legenda = null;
                        return null;
                    }
                    valores.Add((dados[i] - '0') * 10 + (dados[i + 1] - '0'));
                    texto.Append((char)dados[i]).Append((char)dados[i + 1]);
                    i += 2;
                    continue;
                }

                int v;
                if (conjunto == 'A')
                    v = b >= 0x20 && b <= 0x5F ? b - 32 : b < 0x20 ? b + 64 : -1;
                else
                    v = b >= 0x20 && b <= 0x7F ? b - 32 : -1;
                if (v < 0)
                {
                    legenda = null;
                    return null;
                }
                valores.Add(v);
                texto.Append(b >= 0x20 ? (char)b : ' ');
                i++;
            }

            int soma = valores[0];
            for (int k = 1; k < valores.Count; k++)
                soma += valores[k] * k;
            valores.Add(soma % 103);
            valores.Add(106);

            StringBuilder larguras = new StringBuilder();
            foreach (int v in valores)
                larguras.Append(Padroes128[v]);
            legenda = texto.ToString();
            return DeLarguras(larguras.ToString());
        }

        public static bool[] Ean13(string digitos, out string legenda)
        {
            legenda = null;
            if (!SoDigitos(digitos) || (digitos.Length != 12 && digitos.Length != 13))
                return null;
            if (digitos.Length == 12)
                digitos += DigitoEan(digitos);
            legenda = digitos;
            StringBuilder m = new StringBuilder("101");
            string paridade = EanParidade[digitos[0] - '0'];
            for (int i = 1; i <= 6; i++)
            {
                string l = EanL[digitos[i] - '0'];
                m.Append(paridade[i - 1] == 'L' ? l : Inverter(Complemento(l)));
            }
            m.Append("01010");
            for (int i = 7; i <= 12; i++)
                m.Append(Complemento(EanL[digitos[i] - '0']));
            m.Append("101");
            return DeModulos(m.ToString());
        }

        public static bool[] Ean8(string digitos, out string legenda)
        {
            legenda = null;
            if (!SoDigitos(digitos) || (digitos.Length != 7 && digitos.Length != 8))
                return null;
            if (digitos.Length == 7)
                digitos += DigitoEan(digitos);
            legenda = digitos;
            StringBuilder m = new StringBuilder("101");
            for (int i = 0; i < 4; i++)
                m.Append(EanL[digitos[i] - '0']);
            m.Append("01010");
            for (int i = 4; i < 8; i++)
                m.Append(Complemento(EanL[digitos[i] - '0']));
            m.Append("101");
            return DeModulos(m.ToString());
        }

        public static bool[] UpcA(string digitos, out string legenda)
        {
            legenda = null;
            if (!SoDigitos(digitos) || (digitos.Length != 11 && digitos.Length != 12))
                return null;
            bool[] r = Ean13("0" + digitos.Substring(0, 11), out legenda);
            if (legenda != null)
                legenda = legenda.Substring(1);
            return r;
        }

        public static bool[] Itf25(string digitos, out string legenda)
        {
            legenda = null;
            if (!SoDigitos(digitos) || digitos.Length < 2)
                return null;
            if (digitos.Length % 2 == 1)
                digitos = "0" + digitos;
            legenda = digitos;
            StringBuilder larguras = new StringBuilder("1111");
            for (int i = 0; i < digitos.Length; i += 2)
            {
                string barras = Itf[digitos[i] - '0'];
                string espacos = Itf[digitos[i + 1] - '0'];
                for (int k = 0; k < 5; k++)
                {
                    larguras.Append(barras[k] == 'w' ? '3' : '1');
                    larguras.Append(espacos[k] == 'w' ? '3' : '1');
                }
            }
            larguras.Append("311");
            return DeLarguras(larguras.ToString());
        }

        static bool Digito(byte b)
        {
            return b >= '0' && b <= '9';
        }

        static bool SoDigitos(string s)
        {
            if (string.IsNullOrEmpty(s))
                return false;
            foreach (char c in s)
                if (c < '0' || c > '9') return false;
            return true;
        }

        static char DigitoEan(string s)
        {
            int soma = 0;
            for (int i = 0; i < s.Length; i++)
            {
                int peso = (s.Length - i) % 2 == 1 ? 3 : 1;
                soma += (s[i] - '0') * peso;
            }
            return (char)('0' + (10 - soma % 10) % 10);
        }

        static string Complemento(string s)
        {
            char[] c = s.ToCharArray();
            for (int i = 0; i < c.Length; i++)
                c[i] = c[i] == '1' ? '0' : '1';
            return new string(c);
        }

        static string Inverter(string s)
        {
            char[] c = s.ToCharArray();
            Array.Reverse(c);
            return new string(c);
        }

        static bool[] DeModulos(string m)
        {
            bool[] r = new bool[m.Length];
            for (int i = 0; i < m.Length; i++)
                r[i] = m[i] == '1';
            return r;
        }

        static bool[] DeLarguras(string larguras)
        {
            List<bool> r = new List<bool>();
            bool barra = true;
            foreach (char c in larguras)
            {
                for (int k = 0; k < c - '0'; k++)
                    r.Add(barra);
                barra = !barra;
            }
            return r.ToArray();
        }
    }
}
