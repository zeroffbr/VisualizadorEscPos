using System;
using System.Collections.Generic;
using System.IO;

namespace VisualizadorEscPos
{
    // Lembra o modelo e as colunas escolhidos para cada arquivo aberto.
    // Fica em %APPDATA%\VisualizadorEscPos\arquivos.ini, uma linha por arquivo,
    // o mais recente primeiro: Modelo|Colunas|Caminho completo.
    static class FormatoArquivos
    {
        const int Maximo = 200;

        class Entrada
        {
            public string Caminho;
            public Modelo Modelo;
            public int Colunas;
        }

        static readonly string arquivo = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "VisualizadorEscPos", "arquivos.ini");
        static List<Entrada> entradas;

        static List<Entrada> Lista
        {
            get
            {
                if (entradas == null)
                    entradas = Ler();
                return entradas;
            }
        }

        static List<Entrada> Ler()
        {
            List<Entrada> lista = new List<Entrada>();
            try
            {
                if (!File.Exists(arquivo))
                    return lista;
                foreach (string linha in File.ReadAllLines(arquivo))
                {
                    string[] partes = linha.Split(new char[] { '|' }, 3);
                    Modelo modelo;
                    int colunas;
                    if (partes.Length == 3 && partes[2].Trim() != ""
                        && Enum.TryParse(partes[0].Trim(), true, out modelo) && Enum.IsDefined(typeof(Modelo), modelo)
                        && int.TryParse(partes[1].Trim(), out colunas) && colunas > 0
                        && Indice(lista, partes[2].Trim()) < 0)
                    {
                        Entrada e = new Entrada();
                        e.Caminho = partes[2].Trim();
                        e.Modelo = modelo;
                        e.Colunas = colunas;
                        lista.Add(e);
                    }
                }
            }
            catch (IOException) { }
            catch (UnauthorizedAccessException) { }
            if (lista.Count > Maximo)
                lista.RemoveRange(Maximo, lista.Count - Maximo);
            return lista;
        }

        static int Indice(List<Entrada> lista, string caminho)
        {
            for (int i = 0; i < lista.Count; i++)
                if (string.Equals(lista[i].Caminho, caminho, StringComparison.OrdinalIgnoreCase))
                    return i;
            return -1;
        }

        // Devolve true e o formato guardado, se o arquivo já foi aberto com outro formato antes.
        public static bool Procurar(string caminho, out Modelo modelo, out int colunas)
        {
            int i = Indice(Lista, caminho);
            if (i < 0)
            {
                modelo = Modelo.Epson;
                colunas = 0;
                return false;
            }
            modelo = Lista[i].Modelo;
            colunas = Lista[i].Colunas;
            return true;
        }

        public static void Lembrar(string caminho, Modelo modelo, int colunas)
        {
            List<Entrada> lista = Lista;
            int i = Indice(lista, caminho);
            if (i == 0 && lista[0].Modelo == modelo && lista[0].Colunas == colunas)
                return;
            if (i >= 0)
                lista.RemoveAt(i);
            Entrada e = new Entrada();
            e.Caminho = caminho;
            e.Modelo = modelo;
            e.Colunas = colunas;
            lista.Insert(0, e);
            if (lista.Count > Maximo)
                lista.RemoveRange(Maximo, lista.Count - Maximo);
            Salvar();
        }

        static void Salvar()
        {
            try
            {
                Directory.CreateDirectory(Path.GetDirectoryName(arquivo));
                List<string> linhas = new List<string>();
                foreach (Entrada e in Lista)
                    linhas.Add(e.Modelo + "|" + e.Colunas + "|" + e.Caminho);
                string temporario = arquivo + ".tmp";
                File.WriteAllLines(temporario, linhas.ToArray());
                if (File.Exists(arquivo))
                    File.Delete(arquivo);
                File.Move(temporario, arquivo);
            }
            catch (IOException) { }
            catch (UnauthorizedAccessException) { }
        }
    }
}
