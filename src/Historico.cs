using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using System.Threading;
using System.Windows.Forms;

namespace VisualizadorEscPos
{
    // Guarda as impressões de cada aba Rede em %APPDATA%\VisualizadorEscPos\historico\redeN.
    // Cada impressão vira dois arquivos: os bytes crus (.prn, que abre direto no visualizador) e um .ini com hora,
    // origem e repasse. Tudo que mexe no disco roda numa fila de fundo, em ordem, para não travar a tela nem o recebimento.
    class Historico
    {
        public static readonly int[] OpcoesMaximo = { 100, 300, 1000 };
        public static readonly int[] OpcoesDias = { 7, 30, 90, 0 };
        const string FormatoHora = "yyyy-MM-dd HH:mm:ss.fff";

        static readonly string raiz = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "VisualizadorEscPos", "historico");
        static readonly Queue<MethodInvoker> fila = new Queue<MethodInvoker>();
        static readonly object trava = new object();
        static Thread trabalhador;
        static bool ocupado;

        readonly string pasta;

        // Chamado na thread de fundo: quem ouve passa para a tela.
        public event Action<string> Falhou;

        public Historico(int id)
        {
            pasta = Path.Combine(raiz, "rede" + id);
        }

        public string Pasta { get { return pasta; } }
        public static string PastaRaiz { get { return raiz; } }

        public static bool Ligado
        {
            get { return Config.Logico("historico.guardar", true); }
            set { Config.Gravar("historico.guardar", value); }
        }

        // Quantas impressões cada aba guarda, as mais novas.
        public static int Maximo
        {
            get { return Math.Max(1, Math.Min(10000, Config.Inteiro("historico.maximo", 300))); }
            set { Config.Gravar("historico.maximo", value); }
        }

        // Impressões mais velhas que isso são apagadas. 0 = sem limite de tempo.
        public static int Dias
        {
            get { return Math.Max(0, Math.Min(3650, Config.Inteiro("historico.dias", 30))); }
            set { Config.Gravar("historico.dias", value); }
        }

        public static DateTime Limite
        {
            get { return Dias > 0 ? DateTime.Now.AddDays(-Dias) : DateTime.MinValue; }
        }

        // Só os nomes dos arquivos, para a numeração continuar de onde parou. É rápido o bastante para a tela.
        public int MaiorNumero()
        {
            int maior = 0;
            try
            {
                if (Directory.Exists(pasta))
                    foreach (string caminho in Directory.GetFiles(pasta, "*.prn"))
                        maior = Math.Max(maior, Numero(caminho));
            }
            catch (IOException) { }
            catch (UnauthorizedAccessException) { }
            return maior;
        }

        // Lê o histórico na fila de fundo, já cortado pelos limites, do mais velho para o mais novo.
        public void Ler(Action<List<Trabalho>> pronto)
        {
            int maximo = Maximo;
            DateTime limite = Limite;
            Enfileirar(delegate
            {
                List<Trabalho> lidos = new List<Trabalho>();
                if (Directory.Exists(pasta))
                {
                    foreach (string sobra in Directory.GetFiles(pasta, "*.tmp"))
                        Tentar(delegate { File.Delete(sobra); });
                    foreach (string caminho in Directory.GetFiles(pasta, "*.prn"))
                    {
                        Trabalho t = null;
                        Tentar(delegate { t = LerTrabalho(caminho); });
                        if (t != null)
                            lidos.Add(t);
                    }
                    foreach (string caminho in Directory.GetFiles(pasta, "*.ini"))
                        if (!File.Exists(Path.ChangeExtension(caminho, ".prn")))
                            Tentar(delegate { File.Delete(caminho); });
                }
                lidos.Sort(delegate(Trabalho a, Trabalho b)
                {
                    int c = a.Numero.CompareTo(b.Numero);
                    return c != 0 ? c : a.Hora.CompareTo(b.Hora);
                });
                int mantidos = 0;
                for (int i = lidos.Count - 1; i >= 0; i--)
                {
                    if (mantidos < maximo && lidos[i].Hora >= limite)
                    {
                        mantidos++;
                        continue;
                    }
                    string velho = lidos[i].Arquivo;
                    Tentar(delegate { ApagarArquivos(velho); });
                    lidos.RemoveAt(i);
                }
                pronto(lidos);
            });
        }

        Trabalho LerTrabalho(string caminho)
        {
            Trabalho t = new Trabalho();
            t.Arquivo = Path.GetFileNameWithoutExtension(caminho);
            t.Numero = Numero(caminho);
            t.Dados = File.ReadAllBytes(caminho);
            if (t.Numero <= 0 || t.Dados.Length == 0)
            {
                ApagarArquivos(t.Arquivo);
                return null;
            }
            t.Hora = File.GetLastWriteTime(caminho);
            t.Origem = "?";
            string info = Path.ChangeExtension(caminho, ".ini");
            if (File.Exists(info))
            {
                foreach (string linha in File.ReadAllLines(info, Encoding.UTF8))
                {
                    int igual = linha.IndexOf('=');
                    if (igual <= 0)
                        continue;
                    string chave = linha.Substring(0, igual).Trim();
                    string valor = linha.Substring(igual + 1).Trim();
                    DateTime hora;
                    if (chave == "hora" && DateTime.TryParseExact(valor, FormatoHora, CultureInfo.InvariantCulture, DateTimeStyles.None, out hora))
                        t.Hora = hora;
                    else if (chave == "origem" && valor.Length > 0)
                        t.Origem = valor;
                    else if (chave == "repasse")
                        t.Repasse = valor;
                    else if (chave == "falha" && valor.Length > 0)
                        t.FalhaRepasse = valor;
                }
            }
            if (t.Repasse == "enviando...")
            {
                t.Repasse = "interrompida";
                t.FalhaRepasse = "o programa fechou antes de terminar o repasse";
            }
            return t;
        }

        // Um arquivo preso ou estragado não impede de ler os outros.
        static void Tentar(MethodInvoker acao)
        {
            try { acao(); }
            catch (IOException) { }
            catch (UnauthorizedAccessException) { }
        }

        static int Numero(string caminho)
        {
            string nome = Path.GetFileNameWithoutExtension(caminho);
            int traco = nome.IndexOf('-');
            int n;
            return int.TryParse(traco > 0 ? nome.Substring(0, traco) : nome, NumberStyles.None, CultureInfo.InvariantCulture, out n) ? n : 0;
        }

        public void Gravar(Trabalho t)
        {
            if (!Ligado)
                return;
            if (t.Arquivo == null)
                t.Arquivo = t.Numero.ToString("D6", CultureInfo.InvariantCulture) + "-" + t.Hora.ToString("yyyyMMdd-HHmmss", CultureInfo.InvariantCulture);
            string arquivo = t.Arquivo;
            byte[] dados = t.Dados;
            string info = Info(t);
            Enfileirar(delegate
            {
                Directory.CreateDirectory(pasta);
                Escrever(Path.Combine(pasta, arquivo + ".prn"), dados);
                Escrever(Path.Combine(pasta, arquivo + ".ini"), Encoding.UTF8.GetBytes(info));
            });
        }

        // Só o .ini, quando o repasse muda de estado.
        public void GravarEstado(Trabalho t)
        {
            if (!Ligado || t.Arquivo == null)
                return;
            string arquivo = t.Arquivo;
            string info = Info(t);
            Enfileirar(delegate
            {
                if (File.Exists(Path.Combine(pasta, arquivo + ".prn")))
                    Escrever(Path.Combine(pasta, arquivo + ".ini"), Encoding.UTF8.GetBytes(info));
            });
        }

        public void Apagar(Trabalho t)
        {
            if (t.Arquivo == null)
                return;
            string arquivo = t.Arquivo;
            Enfileirar(delegate { ApagarArquivos(arquivo); });
        }

        public void Limpar()
        {
            Enfileirar(delegate
            {
                if (!Directory.Exists(pasta))
                    return;
                foreach (string caminho in Directory.GetFiles(pasta))
                {
                    string ext = Path.GetExtension(caminho).ToLowerInvariant();
                    if (ext == ".prn" || ext == ".ini" || ext == ".tmp")
                        File.Delete(caminho);
                }
            });
        }

        public void ApagarPasta()
        {
            Enfileirar(delegate
            {
                if (Directory.Exists(pasta))
                    Directory.Delete(pasta, true);
            });
        }

        // Ao fechar o programa: dá um tempo para a fila terminar de gravar.
        public static bool Esperar(int milissegundos)
        {
            DateTime fim = DateTime.Now.AddMilliseconds(milissegundos);
            lock (trava)
            {
                while (fila.Count > 0 || ocupado)
                {
                    int resta = (int)(fim - DateTime.Now).TotalMilliseconds;
                    if (resta <= 0)
                        return false;
                    Monitor.Wait(trava, resta);
                }
            }
            return true;
        }

        void ApagarArquivos(string arquivo)
        {
            foreach (string ext in new string[] { ".prn", ".ini" })
            {
                string caminho = Path.Combine(pasta, arquivo + ext);
                if (File.Exists(caminho))
                    File.Delete(caminho);
            }
        }

        static string Info(Trabalho t)
        {
            StringBuilder sb = new StringBuilder();
            sb.Append("hora=").Append(t.Hora.ToString(FormatoHora, CultureInfo.InvariantCulture)).Append("\r\n");
            sb.Append("origem=").Append(Linha(t.Origem)).Append("\r\n");
            sb.Append("repasse=").Append(Linha(t.Repasse)).Append("\r\n");
            if (t.FalhaRepasse != null)
                sb.Append("falha=").Append(Linha(t.FalhaRepasse)).Append("\r\n");
            return sb.ToString();
        }

        static string Linha(string texto)
        {
            return (texto ?? "").Replace('\r', ' ').Replace('\n', ' ');
        }

        // Grava num .tmp e troca, para não ficar arquivo pela metade se o programa cair no meio.
        static void Escrever(string caminho, byte[] dados)
        {
            string temporario = caminho + ".tmp";
            File.WriteAllBytes(temporario, dados);
            if (File.Exists(caminho))
                File.Delete(caminho);
            File.Move(temporario, caminho);
        }

        void Enfileirar(MethodInvoker acao)
        {
            MethodInvoker protegida = delegate
            {
                try { acao(); }
                catch (Exception ex)
                {
                    if (ex is IOException || ex is UnauthorizedAccessException || ex is NotSupportedException)
                    {
                        Action<string> aviso = Falhou;
                        if (aviso != null) aviso(ex.Message);
                    }
                    else
                        throw;
                }
            };
            lock (trava)
            {
                fila.Enqueue(protegida);
                if (trabalhador == null)
                {
                    trabalhador = new Thread(Rodar);
                    trabalhador.IsBackground = true;
                    trabalhador.Name = "Histórico em disco";
                    trabalhador.Start();
                }
                Monitor.PulseAll(trava);
            }
        }

        static void Rodar()
        {
            while (true)
            {
                MethodInvoker acao;
                lock (trava)
                {
                    ocupado = false;
                    Monitor.PulseAll(trava);
                    while (fila.Count == 0)
                        Monitor.Wait(trava);
                    acao = fila.Dequeue();
                    ocupado = true;
                }
                try { acao(); }
                catch (Exception) { }
            }
        }
    }
}
