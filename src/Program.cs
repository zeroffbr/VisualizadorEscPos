using System;
using System.Windows.Forms;

namespace VisualizadorEscPos
{
    static class Program
    {
        [STAThread]
        static void Main(string[] args)
        {
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            FormatoSaida formato;
            if (args.Length >= 3 && LerFormato(args[1], out formato))
            {
                int? colunas = null;
                int lidas;
                if (args.Length >= 4)
                    colunas = int.TryParse(args[3], out lidas) ? lidas : 48;
                Modelo? modelo = null;
                if (args.Length >= 5)
                    modelo = LerModelo(args[4]);
                Environment.ExitCode = FormPrincipal.Exportar(args[0], args[2], formato, colunas, modelo);
                return;
            }
            Application.Run(new FormPrincipal(args));
        }

        static bool LerFormato(string texto, out FormatoSaida formato)
        {
            if (!texto.StartsWith("/", StringComparison.Ordinal))
            {
                formato = FormatoSaida.Png;
                return false;
            }
            switch (texto.TrimStart('/').ToLowerInvariant())
            {
                case "png": formato = FormatoSaida.Png; return true;
                case "pdf": formato = FormatoSaida.Pdf; return true;
                case "txt": formato = FormatoSaida.Texto; return true;
                default: formato = FormatoSaida.Png; return false;
            }
        }

        static Modelo LerModelo(string texto)
        {
            switch (texto.ToLowerInvariant())
            {
                case "bematech": return Modelo.Bematech;
                case "elgin": return Modelo.Elgin;
                case "daruma": return Modelo.Daruma;
                default: return Modelo.Epson;
            }
        }
    }
}
