using System;

namespace VisualizadorEscPos
{
    // Gaveta e bipe: se uma impressão manda abrir a gaveta ou bipar. Quem decide é o
    // interpretador, porque o comando muda com o modelo (ESC p, ESC v, ESC 0x80,
    // DLE DC4, ESC B, ESC ( A, BEL). O resultado fica guardado no Trabalho e só é
    // refeito se o modelo da aba mudar.
    static class Sinais
    {
        public static void De(Trabalho t, Modelo modelo)
        {
            if (t.SinaisLidos && t.SinaisModelo == modelo)
                return;
            try
            {
                InterpretadorEscPos interpretador = new InterpretadorEscPos(t.Dados, 48, modelo, t.Inicio, t.Fim);
                interpretador.Interpretar();
                Guardar(t, modelo, interpretador);
            }
            catch (Exception)
            {
                t.AbreGaveta = false;
                t.Bipa = false;
                t.SinaisModelo = modelo;
                t.SinaisLidos = true;
            }
        }

        public static void Guardar(Trabalho t, Modelo modelo, InterpretadorEscPos interpretador)
        {
            t.AbreGaveta = interpretador.AbreGaveta;
            t.Bipa = interpretador.Bipa;
            t.SinaisModelo = modelo;
            t.SinaisLidos = true;
        }

        // Texto da coluna da lista.
        public static string Coluna(Trabalho t)
        {
            if (t.AbreGaveta && t.Bipa) return "gaveta, bipe";
            if (t.AbreGaveta) return "gaveta";
            if (t.Bipa) return "bipe";
            return "";
        }

        // Pedaço da barra de status ("  —  abre a gaveta e bipa"), ou "".
        public static string Situacao(bool abreGaveta, bool bipa)
        {
            string s = InterpretadorEscPos.DescreverSinais(abreGaveta, bipa);
            return s.Length > 0 ? "  —  " + s : "";
        }
    }
}
