using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.IO;
using System.Net;
using System.Net.Sockets;
using System.Runtime.InteropServices;
using System.Threading;

namespace VisualizadorEscPos
{
    // Para onde uma aba Rede repassa as impressões recebidas.
    class Destino
    {
        public const int PortaPadrao = 9100;
        const string PrefixoImpressora = "impressora:";
        const string PrefixoEndereco = "tcp:";

        public bool Impressora;
        public string Nome;
        public string Host;
        public int Porta;

        public static Destino DaImpressora(string nome)
        {
            Destino d = new Destino();
            d.Impressora = true;
            d.Nome = nome;
            return d;
        }

        // Aceita "192.168.0.50:9100", "192.168.0.50" (porta 9100) e "COZINHA-PC:9100".
        public static Destino DoEndereco(string texto)
        {
            texto = (texto ?? "").Trim();
            if (texto.Length == 0)
                return null;
            string host = texto;
            int porta = PortaPadrao;
            int doisPontos = texto.LastIndexOf(':');
            if (doisPontos >= 0 && texto.IndexOf(':') == doisPontos)
            {
                host = texto.Substring(0, doisPontos).Trim();
                if (!int.TryParse(texto.Substring(doisPontos + 1).Trim(), out porta) || porta < 1 || porta > 65535)
                    return null;
            }
            if (host.Length == 0 || host.IndexOf(' ') >= 0)
                return null;
            Destino d = new Destino();
            d.Host = host;
            d.Porta = porta;
            return d;
        }

        public static Destino Ler(string texto)
        {
            if (string.IsNullOrEmpty(texto))
                return null;
            if (texto.StartsWith(PrefixoImpressora))
            {
                string nome = texto.Substring(PrefixoImpressora.Length);
                return nome.Length > 0 ? DaImpressora(nome) : null;
            }
            if (texto.StartsWith(PrefixoEndereco))
                return DoEndereco(texto.Substring(PrefixoEndereco.Length));
            return null;
        }

        public string Gravar()
        {
            return Impressora ? PrefixoImpressora + Nome : PrefixoEndereco + Endereco;
        }

        public string Endereco { get { return Host + ":" + Porta; } }
        public string Descricao { get { return Impressora ? Nome : Endereco; } }

        public bool Local
        {
            get
            {
                if (Impressora)
                    return false;
                if (string.Equals(Host, "localhost", StringComparison.OrdinalIgnoreCase))
                    return true;
                try
                {
                    string maquina = Dns.GetHostName();
                    if (string.Equals(Host, maquina, StringComparison.OrdinalIgnoreCase))
                        return true;
                    IPAddress ip;
                    if (!IPAddress.TryParse(Host, out ip))
                        return false;
                    if (IPAddress.IsLoopback(ip) || ip.Equals(IPAddress.Any) || ip.Equals(IPAddress.IPv6Any))
                        return true;
                    foreach (IPAddress proprio in Dns.GetHostAddresses(maquina))
                        if (proprio.Equals(ip))
                            return true;
                }
                catch (SocketException) { }
                return false;
            }
        }
    }

    // Manda as impressões de uma aba, uma de cada vez e na ordem em que chegaram, sem travar a tela.
    class Repassador
    {
        const int EsperaConexao = 3000;
        const int EsperaEnvio = 10000;
        const int EsperaResposta = 2000;

        readonly Queue<Action> fila = new Queue<Action>();
        bool trabalhando;

        // aoTerminar recebe null se deu certo, ou o motivo da falha. Roda fora da thread da tela.
        public void Enviar(Destino destino, byte[] dados, string nomeTrabalho, Action<string> aoTerminar)
        {
            lock (fila)
            {
                fila.Enqueue(delegate
                {
                    string falha = null;
                    try
                    {
                        if (destino.Impressora)
                            EnviarParaImpressora(destino.Nome, dados, nomeTrabalho);
                        else
                            EnviarParaEndereco(destino.Host, destino.Porta, dados);
                    }
                    catch (Exception ex)
                    {
                        falha = ex.Message;
                    }
                    aoTerminar(falha);
                });
                if (trabalhando)
                    return;
                trabalhando = true;
            }
            Thread t = new Thread(Processar);
            t.IsBackground = true;
            t.Name = "Repasse";
            t.Start();
        }

        void Processar()
        {
            while (true)
            {
                Action proximo;
                lock (fila)
                {
                    if (fila.Count == 0)
                    {
                        trabalhando = false;
                        return;
                    }
                    proximo = fila.Dequeue();
                }
                proximo();
            }
        }

        static void EnviarParaEndereco(string host, int porta, byte[] dados)
        {
            using (TcpClient cliente = new TcpClient())
            {
                IAsyncResult conexao = cliente.BeginConnect(host, porta, null, null);
                if (!conexao.AsyncWaitHandle.WaitOne(EsperaConexao))
                    throw new IOException("sem resposta em " + EsperaConexao / 1000 + " s");
                try
                {
                    cliente.EndConnect(conexao);
                }
                catch (SocketException ex)
                {
                    throw new IOException(ex.Message);
                }
                cliente.SendTimeout = EsperaEnvio;
                cliente.ReceiveTimeout = EsperaResposta;
                NetworkStream fluxo = cliente.GetStream();
                fluxo.Write(dados, 0, dados.Length);
                cliente.Client.Shutdown(SocketShutdown.Send);
                // Lê o que a impressora responder (status) até ela fechar, para não cortar a conexão no meio.
                byte[] resposta = new byte[256];
                try
                {
                    while (fluxo.Read(resposta, 0, resposta.Length) > 0) { }
                }
                catch (IOException) { }
            }
        }

        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
        struct DocInfo1
        {
            [MarshalAs(UnmanagedType.LPWStr)] public string NomeDocumento;
            [MarshalAs(UnmanagedType.LPWStr)] public string ArquivoSaida;
            [MarshalAs(UnmanagedType.LPWStr)] public string TipoDados;
        }

        [DllImport("winspool.drv", EntryPoint = "OpenPrinterW", CharSet = CharSet.Unicode, SetLastError = true)]
        static extern bool OpenPrinter(string nome, out IntPtr impressora, IntPtr padrao);

        [DllImport("winspool.drv", SetLastError = true)]
        static extern bool ClosePrinter(IntPtr impressora);

        [DllImport("winspool.drv", EntryPoint = "StartDocPrinterW", CharSet = CharSet.Unicode, SetLastError = true)]
        static extern int StartDocPrinter(IntPtr impressora, int nivel, ref DocInfo1 documento);

        [DllImport("winspool.drv", SetLastError = true)]
        static extern bool EndDocPrinter(IntPtr impressora);

        [DllImport("winspool.drv", SetLastError = true)]
        static extern bool StartPagePrinter(IntPtr impressora);

        [DllImport("winspool.drv", SetLastError = true)]
        static extern bool EndPagePrinter(IntPtr impressora);

        [DllImport("winspool.drv", SetLastError = true)]
        static extern bool WritePrinter(IntPtr impressora, byte[] dados, int tamanho, out int escritos);

        static Exception ErroWindows(string etapa)
        {
            return new IOException(etapa + ": " + new Win32Exception(Marshal.GetLastWin32Error()).Message);
        }

        // Envia os bytes crus (RAW) pelo spooler do Windows, como o ACBr faz com uma impressora instalada.
        static void EnviarParaImpressora(string nome, byte[] dados, string nomeTrabalho)
        {
            IntPtr impressora;
            if (!OpenPrinter(nome, out impressora, IntPtr.Zero))
                throw ErroWindows("não abriu a impressora \"" + nome + "\"");
            try
            {
                DocInfo1 documento = new DocInfo1();
                documento.NomeDocumento = nomeTrabalho;
                documento.TipoDados = "RAW";
                if (StartDocPrinter(impressora, 1, ref documento) == 0)
                    throw ErroWindows("a impressora recusou o trabalho");
                try
                {
                    if (!StartPagePrinter(impressora))
                        throw ErroWindows("a impressora recusou a página");
                    int escritos;
                    bool escreveu = WritePrinter(impressora, dados, dados.Length, out escritos);
                    if (!escreveu)
                        throw ErroWindows("falha ao enviar os dados");
                    if (escritos != dados.Length)
                        throw new IOException("a impressora aceitou só " + escritos + " de " + dados.Length + " bytes");
                    EndPagePrinter(impressora);
                }
                finally
                {
                    EndDocPrinter(impressora);
                }
            }
            finally
            {
                ClosePrinter(impressora);
            }
        }

        public static List<string> ImpressorasInstaladas()
        {
            List<string> nomes = new List<string>();
            try
            {
                foreach (string nome in System.Drawing.Printing.PrinterSettings.InstalledPrinters)
                    nomes.Add(nome);
            }
            catch (Exception) { }
            nomes.Sort(StringComparer.CurrentCultureIgnoreCase);
            return nomes;
        }
    }
}
