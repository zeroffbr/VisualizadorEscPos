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

        // CODE39: cada caractere tem 5 barras e 4 espaços (n = estreito, w = largo), começando por barra.
        const string Caracteres39 = "0123456789ABCDEFGHIJKLMNOPQRSTUVWXYZ-. $/+%*";
        static readonly string[] Padroes39 =
        {
            "nnnwwnwnn", "wnnwnnnnw", "nnwwnnnnw", "wnwwnnnnn", "nnnwwnnnw", "wnnwwnnnn", "nnwwwnnnn", "nnnwnnwnw", "wnnwnnwnn", "nnwwnnwnn",
            "wnnnnwnnw", "nnwnnwnnw", "wnwnnwnnn", "nnnnwwnnw", "wnnnwwnnn", "nnwnwwnnn", "nnnnnwwnw", "wnnnnwwnn", "nnwnnwwnn", "nnnnwwwnn",
            "wnnnnnnww", "nnwnnnnww", "wnwnnnnwn", "nnnnwnnww", "wnnnwnnwn", "nnwnwnnwn", "nnnnnnwww", "wnnnnnwwn", "nnwnnnwwn", "nnnnwnwwn",
            "wwnnnnnnw", "nwwnnnnnw", "wwwnnnnnn", "nwnnwnnnw", "wwnnwnnnn", "nwwnwnnnn", "nwnnnnwnw", "wwnnnnwnn", "nwwnnnwnn", "nwnwnwnnn",
            "nwnwnnnwn", "nwnnnwnwn", "nnnwnwnwn", "nwnnwnwnn"
        };

        // CODE93: largura (em módulos) de 3 barras e 3 espaços; os 4 últimos são os caracteres de troca ($) (%) (/) (+).
        const string Caracteres93 = "0123456789ABCDEFGHIJKLMNOPQRSTUVWXYZ-. $/+%";
        static readonly string[] Padroes93 =
        {
            "131112", "111213", "111312", "111411", "121113", "121212", "121311", "111114", "131211", "141111",
            "211113", "211212", "211311", "221112", "221211", "231111", "112113", "112212", "112311", "122112",
            "132111", "111123", "111222", "111321", "121122", "131121", "212112", "212211", "211122", "211221",
            "221121", "222111", "112122", "112221", "122121", "123111", "121131", "311112", "311211", "321111",
            "112131", "113121", "211131", "121221", "312111", "311121", "122211"
        };
        const string Inicio93 = "111141";

        // CODABAR (NW-7): 4 barras e 3 espaços (n = estreito, w = largo), começando por barra.
        const string CaracteresCodabar = "0123456789-$:/.+ABCD";
        static readonly string[] PadroesCodabar =
        {
            "nnnnnww", "nnnnwwn", "nnnwnnw", "wwnnnnn", "nnwnnwn", "wnnnnwn", "nwnnnnw", "nwnnwnn", "nwwnnnn", "wnnwnnn",
            "nnnwwnn", "nnwwnnn", "wnnnwnw", "wnwnnnw", "wnwnwnn", "nnwnwnw", "nnwwnwn", "nwnwnnw", "nnnwnww", "nnnwwwn"
        };

        // UPC-E: paridade dos 6 dígitos pelo dígito verificador, para o sistema numérico 0 (E = par, O = ímpar).
        static readonly string[] ParidadeUpcE = { "EEEOOO", "EEOEOO", "EEOOEO", "EEOOOE", "EOEEOO", "EOOEEO", "EOOOEE", "EOEOEO", "EOEOOE", "EOOEOE" };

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

        public static bool[] Code39(byte[] dados, out string legenda)
        {
            legenda = null;
            string texto = Encoding.ASCII.GetString(dados);
            if (texto.StartsWith("*"))
                texto = texto.Substring(1);
            if (texto.EndsWith("*"))
                texto = texto.Substring(0, texto.Length - 1);
            if (texto.Length == 0 || texto.IndexOf('*') >= 0)
                return null;
            StringBuilder larguras = new StringBuilder();
            foreach (char c in "*" + texto + "*")
            {
                int v = Caracteres39.IndexOf(c);
                if (v < 0)
                    return null;
                if (larguras.Length > 0)
                    larguras.Append('1');
                foreach (char e in Padroes39[v])
                    larguras.Append(e == 'w' ? '3' : '1');
            }
            legenda = "*" + texto + "*";
            return DeLarguras(larguras.ToString());
        }

        public static bool[] Code93(byte[] dados, out string legenda)
        {
            legenda = null;
            if (dados.Length == 0)
                return null;
            List<int> valores = new List<int>();
            StringBuilder texto = new StringBuilder();
            foreach (byte b in dados)
            {
                if (b > 127)
                    return null;
                char c = (char)b;
                int v = Caracteres93.IndexOf(c);
                if (v >= 0)
                    valores.Add(v);
                else
                {
                    string troca = Troca93(b);
                    valores.Add(Caracteres93.Length + "$%/+".IndexOf(troca[0]));
                    valores.Add(Caracteres93.IndexOf(troca[1]));
                }
                texto.Append(b >= 0x20 && b < 0x7F ? c : ' ');
            }
            valores.Add(Verificador93(valores, 20));
            valores.Add(Verificador93(valores, 15));

            StringBuilder larguras = new StringBuilder(Inicio93);
            foreach (int v in valores)
                larguras.Append(Padroes93[v]);
            larguras.Append(Inicio93).Append('1');
            legenda = texto.ToString();
            return DeLarguras(larguras.ToString());
        }

        // Tabela ASCII completa do CODE93: o caractere de troca e a letra que vem depois dele.
        static string Troca93(byte b)
        {
            if (b == 0) return "%U";
            if (b <= 26) return "$" + (char)('A' + b - 1);
            if (b <= 31) return "%" + (char)('A' + b - 27);
            if (b >= '!' && b <= ',') return "/" + (char)('A' + b - '!');
            if (b == ':') return "/Z";
            if (b >= ';' && b <= '?') return "%" + (char)('F' + b - ';');
            if (b == '@') return "%V";
            if (b >= '[' && b <= '_') return "%" + (char)('K' + b - '[');
            if (b == '`') return "%W";
            if (b >= 'a' && b <= 'z') return "+" + (char)('A' + b - 'a');
            return "%" + (char)('P' + b - '{');
        }

        static int Verificador93(List<int> valores, int pesoMaximo)
        {
            int soma = 0;
            int peso = 1;
            for (int i = valores.Count - 1; i >= 0; i--)
            {
                soma += valores[i] * peso;
                peso = peso == pesoMaximo ? 1 : peso + 1;
            }
            return soma % 47;
        }

        public static bool[] Codabar(byte[] dados, out string legenda)
        {
            legenda = null;
            string texto = Encoding.ASCII.GetString(dados).ToUpperInvariant();
            if (texto.Length == 0)
                return null;
            bool temInicio = "ABCD".IndexOf(texto[0]) >= 0;
            bool temFim = texto.Length >= 2 && "ABCD".IndexOf(texto[texto.Length - 1]) >= 0;
            if (!temInicio && !temFim)
                texto = "A" + texto + "A";
            else if (!temInicio || !temFim)
                return null;
            StringBuilder larguras = new StringBuilder();
            for (int i = 0; i < texto.Length; i++)
            {
                int v = CaracteresCodabar.IndexOf(texto[i]);
                bool inicioOuFim = i == 0 || i == texto.Length - 1;
                if (v < 0 || (v >= 16) != inicioOuFim)
                    return null;
                if (i > 0)
                    larguras.Append('1');
                foreach (char e in PadroesCodabar[v])
                    larguras.Append(e == 'w' ? '3' : '1');
            }
            legenda = texto;
            return DeLarguras(larguras.ToString());
        }

        public static bool[] UpcE(string digitos, out string legenda)
        {
            legenda = null;
            if (!SoDigitos(digitos))
                return null;
            char sistema;
            string meio;
            char verificador;
            switch (digitos.Length)
            {
                case 6:
                    sistema = '0'; meio = digitos; verificador = ' ';
                    break;
                case 7:
                case 8:
                    sistema = digitos[0]; meio = digitos.Substring(1, 6); verificador = digitos.Length == 8 ? digitos[7] : ' ';
                    break;
                case 11:
                case 12:
                    sistema = digitos[0];
                    meio = ComprimirUpcE(digitos.Substring(0, 11));
                    if (meio == null)
                        return null;
                    verificador = digitos.Length == 12 ? digitos[11] : ' ';
                    break;
                default:
                    return null;
            }
            if (sistema != '0' && sistema != '1')
                return null;
            if (verificador == ' ')
                verificador = DigitoEan(ExpandirUpcE(sistema, meio));
            legenda = sistema + meio + verificador;

            string paridade = ParidadeUpcE[verificador - '0'];
            StringBuilder m = new StringBuilder("101");
            for (int i = 0; i < 6; i++)
            {
                string l = EanL[meio[i] - '0'];
                bool par = (paridade[i] == 'E') == (sistema == '0');
                m.Append(par ? Inverter(Complemento(l)) : l);
            }
            m.Append("010101");
            return DeModulos(m.ToString());
        }

        // Os 11 primeiros dígitos do UPC-A que o UPC-E representa.
        static string ExpandirUpcE(char sistema, string e)
        {
            string f;
            switch (e[5])
            {
                case '0':
                case '1':
                case '2': f = e.Substring(0, 2) + e[5] + "0000" + e.Substring(2, 3); break;
                case '3': f = e.Substring(0, 3) + "00000" + e.Substring(3, 2); break;
                case '4': f = e.Substring(0, 4) + "00000" + e[4]; break;
                default: f = e.Substring(0, 5) + "0000" + e[5]; break;
            }
            return sistema + f;
        }

        static string ComprimirUpcE(string upcA)
        {
            string fab = upcA.Substring(1, 5);
            string prod = upcA.Substring(6, 5);
            string[] candidatos =
            {
                fab.Substring(0, 2) + prod.Substring(2, 3) + fab[2],
                fab.Substring(0, 3) + prod.Substring(3, 2) + "3",
                fab.Substring(0, 4) + prod[4] + "4",
                fab + prod[4]
            };
            foreach (string c in candidatos)
                if (ExpandirUpcE(upcA[0], c) == upcA)
                    return c;
            return null;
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
