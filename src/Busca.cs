using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;

namespace VisualizadorEscPos
{
    // Procura um texto nas impressões como elas saem no papel. Não diferencia
    // maiúsculas, minúsculas nem acentos ("joao" acha "JOÃO"), e qualquer
    // sequência de espaços ou quebras de linha conta como um espaço só.
    static class Busca
    {
        public static string Normalizar(string s)
        {
            if (string.IsNullOrEmpty(s))
                return "";
            string decomposto = s.Normalize(NormalizationForm.FormD);
            StringBuilder sb = new StringBuilder(decomposto.Length);
            bool espaco = false;
            foreach (char c in decomposto)
            {
                if (CharUnicodeInfo.GetUnicodeCategory(c) == UnicodeCategory.NonSpacingMark)
                    continue;
                if (char.IsWhiteSpace(c) || char.IsControl(c))
                {
                    espaco = sb.Length > 0;
                    continue;
                }
                if (espaco)
                {
                    sb.Append(' ');
                    espaco = false;
                }
                sb.Append(char.ToUpperInvariant(c));
            }
            return sb.ToString();
        }

        public static bool Contem(string textoNormalizado, string termoNormalizado)
        {
            return termoNormalizado.Length > 0 && textoNormalizado != null
                && textoNormalizado.IndexOf(termoNormalizado, StringComparison.Ordinal) >= 0;
        }

        // O texto da impressão, guardado no Trabalho para as próximas buscas.
        // Muda se o modelo ou as colunas da aba mudarem (página de código, quebra de linha).
        public static bool Bate(Trabalho t, string termoNormalizado, int colunas, Modelo modelo)
        {
            if (termoNormalizado.Length == 0)
                return true;
            if (t.BuscaTexto == null || t.BuscaColunas != colunas || t.BuscaModelo != modelo)
            {
                string texto;
                try
                {
                    InterpretadorEscPos interpretador = new InterpretadorEscPos(t.Dados, colunas, modelo, t.Inicio, t.Fim);
                    interpretador.Interpretar();
                    texto = Exportacao.Texto(interpretador.Linhas, colunas);
                    Sinais.Guardar(t, modelo, interpretador);
                }
                catch (Exception)
                {
                    texto = "";
                }
                t.BuscaTexto = Normalizar(texto);
                // Uma palavra que a impressora quebrou no fim da linha ("SIL" / "VA") também é achada.
                t.BuscaJunto = Normalizar(texto.Replace("\r\n", ""));
                t.BuscaColunas = colunas;
                t.BuscaModelo = modelo;
            }
            return Contem(t.BuscaTexto, termoNormalizado) || Contem(t.BuscaJunto, termoNormalizado);
        }

        public static string TextoDaLinha(Linha l)
        {
            if (l.Tipo == TipoLinha.Aviso || l.Tipo == TipoLinha.Corte)
                return l.Aviso ?? "";
            if (l.Tipo == TipoLinha.Imagem)
                return l.Descricao ?? "";
            StringBuilder sb = new StringBuilder();
            foreach (Trecho t in l.Trechos)
                sb.Append(t.Texto.ToString());
            return sb.ToString();
        }

        // Índices das linhas do cupom onde o texto aparece. Quando o texto foi
        // quebrado entre duas linhas, as duas entram.
        public static List<int> LinhasCom(List<Linha> linhas, string termoNormalizado)
        {
            List<int> achadas = new List<int>();
            if (linhas == null || termoNormalizado.Length == 0)
                return achadas;
            string[] textos = new string[linhas.Count];
            string[] crus = new string[linhas.Count];
            for (int i = 0; i < linhas.Count; i++)
            {
                crus[i] = TextoDaLinha(linhas[i]).TrimEnd();
                textos[i] = Normalizar(crus[i]);
            }
            for (int i = 0; i < linhas.Count; i++)
            {
                if (Contem(textos[i], termoNormalizado))
                {
                    if (achadas.Count == 0 || achadas[achadas.Count - 1] != i)
                        achadas.Add(i);
                    continue;
                }
                if (i + 1 >= linhas.Count || textos[i].Length == 0 || textos[i + 1].Length == 0)
                    continue;
                string comEspaco = Normalizar(crus[i] + " " + crus[i + 1]);
                string junto = Normalizar(crus[i] + crus[i + 1]);
                if ((Contem(comEspaco, termoNormalizado) || Contem(junto, termoNormalizado))
                    && !Contem(textos[i + 1], termoNormalizado))
                {
                    if (achadas.Count == 0 || achadas[achadas.Count - 1] != i)
                        achadas.Add(i);
                    achadas.Add(i + 1);
                }
            }
            return achadas;
        }
    }
}
