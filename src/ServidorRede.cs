using System;
using System.Collections.Generic;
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
        // Texto da impressão para a busca no histórico, calculado na primeira busca (Busca.Bate).
        public string BuscaTexto, BuscaJunto;
        public int BuscaColunas;
        public Modelo BuscaModelo;
        // Se a impressão abre a gaveta ou bipa, para o modelo SinaisModelo (Sinais.De).
        public bool SinaisLidos, AbreGaveta, Bipa;
        public Modelo SinaisModelo;

        // Uma via de uma impressão com cortes (Vias.De): Pai é a impressão inteira, Dados é o
        // mesmo vetor dela e a via vai de Inicio a Fim (Fim 0 = até o fim). Numa impressão, Pai é null.
        public Trabalho Pai;
        public int Inicio, Fim;
        public int Via, TotalVias;
        // Na impressão inteira: as vias separadas para o modelo ViasModelo (null = uma via só).
        public List<Trabalho> Vias;
        public bool ViasLidas;
        public Modelo ViasModelo;

        public Trabalho Impressao { get { return Pai ?? this; } }
        public int Tamanho { get { return (Fim > 0 ? Fim : Dados.Length) - Inicio; } }
        public string Rotulo { get { return Via > 0 ? Numero + "." + Via : Numero.ToString(); } }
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

        // Lê o modelo da aba na hora do pedido: decide como responder ao ENQ, que cada
        // fabricante usa de um jeito.
        public Func<Modelo> LerModelo;
        // Avisa a aba de cada ENQ recebido e como foi respondido, para conferir o modelo.
        public event Action<string> PedidoEnq;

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
                    ResponderStatus(fluxo, buffer, lidos, origem);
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

        // Responde aos pedidos de status como uma impressora pronta, para o programa não travar
        // esperando. Os pedidos de 3 bytes ou mais são respondidos onde estiverem. Os de 1 e 2
        // bytes (ENQ, GS ENQ, ESC 0xC3...) só quando o trecho recebido não tem nada além de
        // pedidos, porque esses bytes aparecem soltos no meio de imagens.
        void ResponderStatus(NetworkStream fluxo, byte[] buffer, int tamanho, string origem)
        {
            bool soPedidos = SoConsultas(buffer, tamanho);
            for (int i = 0; i < tamanho; i++)
            {
                byte[] resposta;
                int usados = Consulta(buffer, i, tamanho, out resposta);
                if (usados == 0 || (usados < 3 && !soPedidos))
                    continue;
                if (buffer[i] == 0x05 && usados == 1)
                    AvisarEnq(origem, resposta);
                i += usados - 1;
                if (resposta == null)
                    continue;
                try { fluxo.Write(resposta, 0, resposta.Length); }
                catch (IOException) { }
            }
        }

        void AvisarEnq(string origem, byte[] resposta)
        {
            Action<string> aviso = PedidoEnq;
            if (aviso == null)
                return;
            string nome = InterpretadorEscPos.NomesModelos[(int)ModeloDaAba()];
            aviso(resposta != null
                ? "ENQ de " + origem + " respondido como " + nome + ": " + resposta[0].ToString("X2")
                : "ENQ de " + origem + " sem resposta, porque o modelo da aba é " + nome);
        }

        Modelo ModeloDaAba()
        {
            Func<Modelo> ler = LerModelo;
            return ler != null ? ler() : Modelo.Epson;
        }

        // Quantos bytes tem o pedido de status que começa em i (0 se não é um) e o que responder.
        // resposta fica null quando o pedido é reconhecido mas não tem resposta neste modelo.
        int Consulta(byte[] dados, int i, int fim, out byte[] resposta)
        {
            resposta = null;
            int resta = fim - i;
            byte a = dados[i];

            // ENQ: um byte de status. Cada fabricante usa os bits de um jeito. Em Epson e Elgin
            // fica sem resposta, mas continua sendo pedido de status e não vira impressão.
            if (a == 0x05)
            {
                Modelo modeloAtual = ModeloDaAba();
                if (modeloAtual == Modelo.Bematech)
                    resposta = new byte[] { BematechEnq };
                else if (modeloAtual == Modelo.Daruma)
                    resposta = new byte[] { DarumaEnq };
                return 1;
            }
            if (resta < 2)
                return 0;
            byte b = dados[i + 1];

            // GS ENQ (Daruma): papel, tampa e gaveta.
            if (a == 0x1D && b == 0x05)
            {
                resposta = new byte[] { DarumaGsEnq };
                return 2;
            }
            // ESC 0xC7, ESC 0xC3 e ESC 0xE5 (Daruma): firmware, modelo e configuração, terminados em CR.
            if (a == 0x1B && (b == 0xC7 || b == 0xC3 || b == 0xE5))
            {
                resposta = TextoDaruma(b == 0xC7 ? "1.00" : b == 0xC3 ? "DR800" : ConfiguracaoDaruma());
                return 2;
            }
            if (resta < 3)
                return 0;
            byte n = dados[i + 2];

            // GS 0xF8 '1' (Bematech): status estendido de 5 bytes.
            if (a == 0x1D && b == 0xF8 && n == 0x31)
            {
                resposta = (byte[])BematechEstendido.Clone();
                return 3;
            }
            if (a == 0x1D && b == 0xF9)
            {
                if (resta < 4)
                    return 0;
                byte m = dados[i + 3];
                // GS 0xF9 'C' 0 (Bematech): conjunto de comandos em uso. 0 = ESC/Bema.
                if (n == 0x43 && m == 0x00)
                {
                    resposta = new byte[] { 0x00 };
                    return 4;
                }
                // GS 0xF9 0x27 n (Bematech): identificação, cada uma com tamanho fixo.
                if (n == 0x27)
                {
                    resposta = InformacaoBematech(m);
                    return resposta != null ? 4 : 0;
                }
                return 0;
            }
            resposta = RespostaConsulta(a, b, n);
            return resposta != null ? 3 : 0;
        }

        // ENQ da Bematech: on-line (bit 0), cabeça abaixada (bit 3), comando executado (bit 5).
        const byte BematechEnq = 0x29;
        // ENQ da Daruma, como o ACBr lê: só o bit 4 (on-line) ligado.
        const byte DarumaEnq = 0x10;
        // GS ENQ da Daruma, como o ACBr lê: só o bit 4 (tampa fechada) ligado.
        const byte DarumaGsEnq = 0x10;

        // GS 0xF8 '1' da Bematech MP-4200 TH, com os bits fixos do manual.
        // 1: pronta, on-line, buffer vazio. 2: com papel, gaveta em nível alto, sem erro, tampa fechada.
        // 3: guilhotina presente e sem erro. 4: cabeça em temperatura normal, modo ESC/Bema. 5: firmware 1.0.
        static readonly byte[] BematechEstendido = { 0x90, 0x91, 0x90, 0x91, 0x10 };

        static byte[] InformacaoBematech(byte n)
        {
            switch (n)
            {
                case 0: case 0x30: return Ascii("MP-4200 TH");
                case 1: case 0x31: return Ascii("VISUALIZADOR00000001");
                case 2: case 0x32: return Ascii("1226");
                case 3: case 0x33: return Ascii("010");
                case 5: case 0x35: return Ascii("01/12/26 08:00:00");
                case 8: case 0x38: return new byte[] { 0x03 };  // interface Ethernet
                default: return null;
            }
        }

        // Posições que o ACBr lê (contando de 1): 9 = guilhotina, 12 = colunas ('0' = 48), 40 = página de código.
        static string ConfiguracaoDaruma()
        {
            char[] texto = new string('0', 48).ToCharArray();
            texto[8] = '1';
            return new string(texto);
        }

        static byte[] TextoDaruma(string texto)
        {
            return Ascii(texto + "\r");
        }

        static byte[] Ascii(string texto)
        {
            return System.Text.Encoding.ASCII.GetBytes(texto);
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

        // Trecho que só tem pedidos de status, um atrás do outro.
        bool SoConsultas(byte[] dados, int tamanho)
        {
            if (tamanho == 0)
                return false;
            int i = 0;
            while (i < tamanho)
            {
                byte[] resposta;
                int usados = Consulta(dados, i, tamanho, out resposta);
                if (usados == 0)
                    return false;
                i += usados;
            }
            return true;
        }

        void Entregar(MemoryStream acumulado, string origem)
        {
            if (acumulado.Length == 0)
                return;
            byte[] dados = acumulado.ToArray();
            // Conexão que só fez consultas de status não vira impressão na lista.
            if (SoConsultas(dados, dados.Length))
            {
                acumulado.SetLength(0);
                return;
            }
            Trabalho t = new Trabalho();
            t.Numero = Interlocked.Increment(ref numero);
            t.Hora = DateTime.Now;
            t.Origem = origem;
            t.Dados = dados;
            acumulado.SetLength(0);
            if (TrabalhoRecebido != null)
                TrabalhoRecebido(t);
        }
    }
}
