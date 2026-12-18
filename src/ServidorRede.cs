using System;
using System.IO;
using System.Net;
using System.Net.Sockets;
using System.Threading;

namespace VisualizadorEscPos
{
    class Trabalho
    {
        public int Numero;
        public DateTime Hora;
        public string Origem;
        public byte[] Dados;
        public string Repasse = "";
        public string FalhaRepasse;
        public string Arquivo;  // nome no histórico em disco, sem extensão
    }

    class ServidorRede
    {
        const int SilencioFimTrabalho = 700;

        TcpListener ouvinte;
        Thread aceitador;
        volatile bool ativo;
        int numero;

        public event Action<Trabalho> TrabalhoRecebido;
        public event Action<string> Erro;

        public bool Ativo { get { return ativo; } }
        public int Porta { get; private set; }
        public bool AceitaRede { get; private set; }

        // A numeração continua depois da última impressão guardada no histórico.
        public void ContinuarDe(int ultimo)
        {
            int atual;
            do
            {
                atual = numero;
                if (atual >= ultimo)
                    return;
            }
            while (Interlocked.CompareExchange(ref numero, ultimo, atual) != atual);
        }

        public void Iniciar(int porta, bool aceitarRede)
        {
            Parar();
            ouvinte = new TcpListener(aceitarRede ? IPAddress.Any : IPAddress.Loopback, porta);
            ouvinte.Start();
            Porta = porta;
            AceitaRede = aceitarRede;
            ativo = true;
            aceitador = new Thread(Aceitar);
            aceitador.IsBackground = true;
            aceitador.Name = "Aceitar conexões " + porta;
            aceitador.Start();
        }

        public void Parar()
        {
            ativo = false;
            if (ouvinte != null)
            {
                try { ouvinte.Stop(); }
                catch (SocketException) { }
                ouvinte = null;
            }
        }

        void Aceitar()
        {
            TcpListener atual = ouvinte;
            while (ativo && atual != null)
            {
                TcpClient cliente;
                try
                {
                    cliente = atual.AcceptTcpClient();
                }
                catch (SocketException ex)
                {
                    if (ativo && Erro != null) Erro(ex.Message);
                    return;
                }
                catch (ObjectDisposedException)
                {
                    return;
                }
                Thread leitor = new Thread(delegate() { Atender(cliente); });
                leitor.IsBackground = true;
                leitor.Start();
            }
        }

        void Atender(TcpClient cliente)
        {
            string origem = "?";
            try
            {
                origem = ((IPEndPoint)cliente.Client.RemoteEndPoint).Address.ToString();
                cliente.ReceiveTimeout = SilencioFimTrabalho;
                NetworkStream fluxo = cliente.GetStream();
                MemoryStream acumulado = new MemoryStream();
                byte[] buffer = new byte[8192];
                while (ativo)
                {
                    int lidos;
                    try
                    {
                        lidos = fluxo.Read(buffer, 0, buffer.Length);
                    }
                    catch (IOException ex)
                    {
                        SocketException se = ex.InnerException as SocketException;
                        if (se != null && se.SocketErrorCode == SocketError.TimedOut)
                        {
                            Entregar(acumulado, origem);
                            continue;
                        }
                        break;
                    }
                    if (lidos <= 0)
                        break;
                    ResponderStatus(fluxo, buffer, lidos);
                    acumulado.Write(buffer, 0, lidos);
                }
                Entregar(acumulado, origem);
            }
            catch (Exception ex)
            {
                if (Erro != null) Erro("Conexão de " + origem + ": " + ex.Message);
            }
            finally
            {
                cliente.Close();
            }
        }

        static void ResponderStatus(NetworkStream fluxo, byte[] buffer, int tamanho)
        {
            for (int i = 0; i + 2 < tamanho; i++)
            {
                byte[] resposta = RespostaConsulta(buffer[i], buffer[i + 1], buffer[i + 2]);
                if (resposta == null)
                    continue;
                try { fluxo.Write(resposta, 0, resposta.Length); }
                catch (IOException) { }
                i += 2;
            }
        }

        // DLE EOT n: status em tempo real. GS r n: papel e gaveta. GS I n: identificação da impressora.
        static byte[] RespostaConsulta(byte a, byte b, byte n)
        {
            if (a == 0x10 && b == 0x04 && n >= 1 && n <= 4)
                return new byte[] { 0x12 };
            if (a == 0x1D && b == 0x72 && (n == 1 || n == 2 || n == 49 || n == 50))
                return new byte[] { 0x00 };
            if (a != 0x1D || b != 0x49)
                return null;
            switch (n)
            {
                case 1: case 49: return new byte[] { 0x20 };
                case 2: case 50: return new byte[] { 0x02 };
                case 3: case 51: return new byte[] { 0x01 };
                case 65: return TextoIdentificacao("1.00 ESC/POS");
                case 66: return TextoIdentificacao("EPSON");
                case 67: return TextoIdentificacao("TM-T20");
                case 68: return TextoIdentificacao("VISUALIZADOR");
                case 69: return TextoIdentificacao("PC437");
                default: return null;
            }
        }

        static byte[] TextoIdentificacao(string texto)
        {
            byte[] resposta = new byte[texto.Length + 2];
            resposta[0] = 0x5F;
            System.Text.Encoding.ASCII.GetBytes(texto, 0, texto.Length, resposta, 1);
            return resposta;
        }

        // Conexão que só fez consultas de status não vira impressão na lista.
        static bool SoConsultas(byte[] dados)
        {
            if (dados.Length % 3 != 0)
                return false;
            for (int i = 0; i < dados.Length; i += 3)
                if (RespostaConsulta(dados[i], dados[i + 1], dados[i + 2]) == null)
                    return false;
            return true;
        }

        void Entregar(MemoryStream acumulado, string origem)
        {
            if (acumulado.Length == 0)
                return;
            if (SoConsultas(acumulado.ToArray()))
            {
                acumulado.SetLength(0);
                return;
            }
            Trabalho t = new Trabalho();
            t.Numero = Interlocked.Increment(ref numero);
            t.Hora = DateTime.Now;
            t.Origem = origem;
            t.Dados = acumulado.ToArray();
            acumulado.SetLength(0);
            if (TrabalhoRecebido != null)
                TrabalhoRecebido(t);
        }
    }
}
