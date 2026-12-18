using System;
using System.Collections.Generic;

namespace VisualizadorEscPos
{
    // Separa uma impressão em vias pelos comandos de corte (GS V, ESC i, ESC m, ESC w,
    // conforme o modelo). Cada via vira um Trabalho que aponta para a impressão inteira
    // (Pai) e usa os mesmos bytes, só com Inicio e Fim. O que vem antes da via é lido
    // sem desenhar, para ela começar com a página de código e o estilo daquele ponto.
    //
    // Um trecho sem nada para ver no papel (só avanço de linha, gaveta, bipe ou um
    // segundo corte) não vira via: fica junto da via anterior. Assim um corte no fim,
    // seguido ou não da gaveta, não cria uma via vazia.
    static class Vias
    {
        // As vias da impressão para o modelo, ou null quando ela tem uma via só.
        public static List<Trabalho> De(Trabalho t, Modelo modelo)
        {
            if (t.Pai != null)
                return null;
            if (t.ViasLidas && t.ViasModelo == modelo)
                return t.Vias;
            t.Vias = null;
            t.ViasModelo = modelo;
            t.ViasLidas = true;
            if (t.Dados == null || !TemCorte(t.Dados))
                return null;
            try
            {
                InterpretadorEscPos interpretador = new InterpretadorEscPos(t.Dados, 48, modelo);
                interpretador.Interpretar();
                Sinais.Guardar(t, modelo, interpretador);
                t.Vias = Separar(t, modelo, interpretador);
            }
            catch (Exception)
            {
                t.Vias = null;
            }
            return t.Vias;
        }

        // Sem nenhum desses pares de bytes não há corte em modelo nenhum, e a impressão
        // nem precisa ser interpretada.
        static bool TemCorte(byte[] d)
        {
            for (int i = 0; i + 1 < d.Length; i++)
            {
                if (d[i] == 0x1D && d[i + 1] == (byte)'V')
                    return true;
                if (d[i] == 0x1B && (d[i + 1] == (byte)'i' || d[i + 1] == (byte)'m' || d[i + 1] == (byte)'w'))
                    return true;
            }
            return false;
        }

        static List<Trabalho> Separar(Trabalho t, Modelo modelo, InterpretadorEscPos interpretador)
        {
            List<Linha> linhas = interpretador.Linhas;
            List<int> cortes = interpretador.FimDosCortes;
            List<int> linhasCorte = interpretador.LinhasDeCorte;
            if (cortes.Count == 0)
                return null;

            // Trechos entre cortes: [inicio, fim) nos bytes e as linhas de cada um.
            List<int[]> vias = new List<int[]>();  // { inicio, fim, primeira linha, linha depois da última }
            int pendente = -1;                      // começo de trechos vazios antes da primeira via
            int pendenteLinha = -1;
            for (int k = 0; k <= cortes.Count; k++)
            {
                int inicio = k == 0 ? 0 : cortes[k - 1];
                int fim = k < cortes.Count ? cortes[k] : t.Dados.Length;
                int linhaIni = k == 0 ? 0 : linhasCorte[k - 1] + 1;
                int linhaFim = k < cortes.Count ? linhasCorte[k] : linhas.Count;
                if (TemConteudo(linhas, linhaIni, linhaFim))
                {
                    if (pendente >= 0)
                    {
                        inicio = pendente;
                        linhaIni = pendenteLinha;
                        pendente = -1;
                    }
                    vias.Add(new int[] { inicio, fim, linhaIni, k < cortes.Count ? linhaFim + 1 : linhaFim });
                }
                else if (vias.Count > 0)
                {
                    int[] anterior = vias[vias.Count - 1];
                    anterior[1] = fim;
                    anterior[3] = k < cortes.Count ? linhaFim + 1 : linhaFim;
                }
                else if (pendente < 0)
                {
                    pendente = inicio;
                    pendenteLinha = linhaIni;
                }
            }
            if (vias.Count < 2)
                return null;

            List<Trabalho> r = new List<Trabalho>();
            for (int i = 0; i < vias.Count; i++)
            {
                int[] v = vias[i];
                Trabalho via = new Trabalho();
                via.Pai = t;
                via.Numero = t.Numero;
                via.Hora = t.Hora;
                via.Origem = t.Origem;
                via.Dados = t.Dados;
                via.Arquivo = t.Arquivo;
                via.Inicio = v[0];
                via.Fim = v[1] >= t.Dados.Length ? 0 : v[1];
                via.Via = i + 1;
                via.TotalVias = vias.Count;
                // Gaveta e bipe da via saem das linhas que ela desenha.
                for (int l = v[2]; l < v[3] && l < linhas.Count; l++)
                {
                    via.AbreGaveta |= linhas[l].AbreGaveta;
                    via.Bipa |= linhas[l].Bipa;
                }
                via.SinaisModelo = modelo;
                via.SinaisLidos = true;
                r.Add(via);
            }
            return r;
        }

        // Algo que aparece no papel: texto que não é só espaço, imagem, código de barras,
        // logotipo ou aviso que não seja de gaveta ou bipe.
        static bool TemConteudo(List<Linha> linhas, int de, int ate)
        {
            for (int i = Math.Max(0, de); i < ate && i < linhas.Count; i++)
            {
                Linha l = linhas[i];
                if (l.Tipo == TipoLinha.Imagem)
                    return true;
                if (l.Tipo == TipoLinha.Aviso && !l.AbreGaveta && !l.Bipa)
                    return true;
                if (l.Tipo == TipoLinha.Texto)
                    foreach (Trecho tr in l.Trechos)
                        for (int c = 0; c < tr.Texto.Length; c++)
                            if (!char.IsWhiteSpace(tr.Texto[c]))
                                return true;
            }
            return false;
        }
    }
}
