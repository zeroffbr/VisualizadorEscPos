using System;
using System.Collections.Generic;
using System.Text;

namespace VisualizadorEscPos
{
    class Estilo
    {
        public bool Negrito;
        public bool Sublinhado;
        public bool Invertido;
        public bool FonteB;
        public bool Italico;
        public int Largura = 1;
        public int Altura = 1;

        public Estilo Copia()
        {
            return (Estilo)MemberwiseClone();
        }

        public bool Igual(Estilo o)
        {
            return o != null && Negrito == o.Negrito && Sublinhado == o.Sublinhado && Invertido == o.Invertido
                && FonteB == o.FonteB && Italico == o.Italico && Largura == o.Largura && Altura == o.Altura;
        }

        public int LarguraPontos { get { return (FonteB ? 9 : 12) * Largura; } }
        public int AlturaPontos { get { return (FonteB ? 17 : 24) * Altura; } }
    }

    class Trecho
    {
        public StringBuilder Texto = new StringBuilder();
        public Estilo Estilo;
        public int[] Origens;
    }

    enum TipoLinha { Texto, Corte, Aviso, Imagem }

    class Linha
    {
        public List<Trecho> Trechos = new List<Trecho>();
        public int Alinhamento;
        public TipoLinha Tipo;
        public string Aviso;
        public int Pontos;
        public bool[,] Imagem;
        public string Descricao;
        public int Recuo;
        public int LarguraReferencia;
        public object Cache;
        public int Primeiro = -1;
        public int Ultimo = -1;
        public int OrigemAlinhamento = -1;
        public int Espaco;  // só na comparação: espaço vazio com esta altura, no lugar de linhas do outro lado
        public string Logo;      // logotipo da memória da impressora: chave usada em Logos (ex. "fs1")
        public string LogoNome;  // nome para mostrar, ex. "logotipo 1"
        public bool AbreGaveta, Bipa;  // aviso de gaveta ou bipe (não conta como conteúdo de uma via)

        public bool Vazia { get { return Trechos.Count == 0; } }

        public List<int> Origem()
        {
            List<int> r = new List<int>();
            for (int i = Primeiro; i <= Ultimo && i >= 0; i++)
                r.Add(i);
            if (OrigemAlinhamento >= 0 && !r.Contains(OrigemAlinhamento))
                r.Add(OrigemAlinhamento);
            foreach (Trecho t in Trechos)
                if (t.Origens != null)
                    foreach (int o in t.Origens)
                        if (!r.Contains(o))
                            r.Add(o);
            r.Sort();
            return r;
        }

        public int AlturaPontos
        {
            get
            {
                int a = 24;
                foreach (Trecho t in Trechos)
                    a = Math.Max(a, t.Estilo.AlturaPontos);
                return a;
            }
        }
    }

    class Comando
    {
        public int Posicao;
        public string Bytes;
        public string Significado;
    }

    enum Modelo { Epson, Bematech, Elgin, Daruma }

    class InterpretadorEscPos
    {
        public static readonly string[] NomesModelos = { "Epson e compatíveis", "Bematech", "Elgin", "Daruma" };

        readonly byte[] d;
        int p;
        readonly int fimVia;
        // Só uma via de uma impressão com cortes: os bytes antes de inicio são lidos
        // sem gerar linhas nem comandos, para a via começar com a página de código,
        // o alinhamento e o estilo que a impressora teria nesse ponto.
        int inicioVia;
        readonly Modelo modelo;
        bool utf8;
        readonly int larguraPapel;
        Estilo estilo;
        int alinhamento;
        char[] tabela;
        string nomeTabela;
        Linha atual = new Linha();
        string dadosQr;
        readonly StringBuilder textoPendente = new StringBuilder();
        int barrasModulo = 3;
        int barrasAltura = 162;
        int hriPosicao;
        bool hriFonteB;
        int qrModulo = 3;
        int qrNivel;
        byte[] bytesQr;
        bool engolirAvanco;
        int inicioTexto;
        int emCurso;
        int ultimoGuardado = -1;
        int origemAlinhamento = -1;
        bool hri;
        int oNegrito = -1, oSublinhado = -1, oInvertido = -1, oFonteB = -1, oItalico = -1, oLargura = -1, oAltura = -1;

        public readonly List<Linha> Linhas = new List<Linha>();
        public readonly List<Comando> Comandos = new List<Comando>();
        // A impressão manda abrir a gaveta ou bipar (qualquer modelo; ver Gaveta e Bipe).
        public bool AbreGaveta;
        public bool Bipa;
        // Cada corte: posição logo depois do comando nos bytes e índice da linha de corte em Linhas.
        public readonly List<int> FimDosCortes = new List<int>();
        public readonly List<int> LinhasDeCorte = new List<int>();

        public InterpretadorEscPos(byte[] dados, int colunas, Modelo modeloImpressora)
            : this(dados, colunas, modeloImpressora, 0, 0)
        {
        }

        // inicio e fim limitam a uma via (fim 0 = até o fim dos bytes).
        public InterpretadorEscPos(byte[] dados, int colunas, Modelo modeloImpressora, int inicio, int fim)
        {
            d = dados;
            fimVia = fim > 0 && fim < dados.Length ? fim : dados.Length;
            inicioVia = Math.Max(0, Math.Min(inicio, fimVia));
            modelo = modeloImpressora;
            larguraPapel = colunas * 12;
            estilo = new Estilo();
            if (modelo == Modelo.Epson)
                DefinirTabela(16);
            else
                DefinirTabelaPorCodigo(850, "CP850");
        }

        bool Bema { get { return modelo == Modelo.Bematech || modelo == Modelo.Elgin; } }

        public void Interpretar()
        {
            while (p < fimVia)
            {
                int ini = p;
                if (inicioVia > 0 && ini >= inicioVia)
                    ComecarVia();
                byte b = d[p++];
                emCurso = Comandos.Count + (textoPendente.Length > 0 ? 1 : 0);
                if (b < 0x20)
                {
                    Estilo antes = estilo.Copia();
                    Controle(ini, b);
                    MarcarOrigens(antes);
                }
                else if (utf8 && b >= 0x80) Caractere(ini, LerUtf8(b));
                else Caractere(ini, tabela[b]);
            }
            FecharTexto();
            if (!atual.Vazia)
                Guardar(atual);
        }

        // Chegou ao começo da via: esquece o que as vias anteriores desenharam,
        // mas mantém o estado da impressora (tabela, estilo, alinhamento, códigos de barras).
        void ComecarVia()
        {
            inicioVia = 0;
            FecharTexto();
            Linhas.Clear();
            Comandos.Clear();
            FimDosCortes.Clear();
            LinhasDeCorte.Clear();
            AbreGaveta = false;
            Bipa = false;
            ultimoGuardado = -1;
            origemAlinhamento = -1;
            oNegrito = oSublinhado = oInvertido = oFonteB = oItalico = oLargura = oAltura = -1;
            if (atual.Vazia)
            {
                atual.Primeiro = -1;
                atual.Ultimo = -1;
                atual.OrigemAlinhamento = -1;
            }
            else
                atual = new Linha();
        }

        void Controle(int ini, byte b)
        {
            if (b == 0x1B) Esc(ini);
            else if (b == 0x1D) Gs(ini);
            else if (b == 0x1C) Fs(ini);
            else if (b == 0x10) Dle(ini);
            else if (b == 0x0A) { AvancarLinha(); Registrar(ini, "LF  avança uma linha"); }
            else if (b == 0x0D) Registrar(ini, "CR  retorno de carro (ignorado)");
            else if (b == 0x09) { Registrar(ini, "HT  tabulação"); Tabular(); }
            else if (b == 0x0C) { Avancar(); Registrar(ini, "FF  fim de página"); }
            else if (b == 0x0F) { estilo.FonteB = true; Registrar(ini, "SI  condensado ligado"); }
            else if (b == 0x12) { estilo.FonteB = false; Registrar(ini, "DC2  condensado desligado"); }
            else if (b == 0x14 && modelo == Modelo.Daruma) { estilo.FonteB = false; Registrar(ini, "DC4  fonte A (normal)"); }
            else if (b == 0x05) Registrar(ini, DescreverEnq());
            else if (b == 0x07) { Bipe(); Registrar(ini, "BEL  bipe"); }
            else Registrar(ini, "Controle 0x" + b.ToString("X2") + " (ignorado)");
        }

        void MarcarOrigens(Estilo antes)
        {
            if (estilo.Negrito != antes.Negrito) oNegrito = emCurso;
            if (estilo.Sublinhado != antes.Sublinhado) oSublinhado = emCurso;
            if (estilo.Invertido != antes.Invertido) oInvertido = emCurso;
            if (estilo.FonteB != antes.FonteB) oFonteB = emCurso;
            if (estilo.Italico != antes.Italico) oItalico = emCurso;
            if (estilo.Largura != antes.Largura) oLargura = emCurso;
            if (estilo.Altura != antes.Altura) oAltura = emCurso;
        }

        int[] OrigensDoEstilo()
        {
            if (hri)
                return null;
            List<int> r = new List<int>();
            Origem(r, estilo.Negrito, oNegrito);
            Origem(r, estilo.Sublinhado, oSublinhado);
            Origem(r, estilo.Invertido, oInvertido);
            Origem(r, estilo.FonteB, oFonteB);
            Origem(r, estilo.Italico, oItalico);
            Origem(r, estilo.Largura != 1, oLargura);
            Origem(r, estilo.Altura != 1, oAltura);
            return r.Count == 0 ? null : r.ToArray();
        }

        static void Origem(List<int> r, bool ativo, int comando)
        {
            if (ativo && comando >= 0 && !r.Contains(comando))
                r.Add(comando);
        }

        void Tocar(Linha l)
        {
            if (l.Primeiro < 0)
                l.Primeiro = emCurso;
            l.Ultimo = Math.Max(l.Ultimo, emCurso);
        }

        void Alinhar(Linha l)
        {
            l.Alinhamento = alinhamento;
            l.OrigemAlinhamento = alinhamento != 0 ? origemAlinhamento : -1;
        }

        void Guardar(Linha l)
        {
            if (l.Primeiro < 0)
                Tocar(l);
            l.Primeiro = Math.Max(0, Math.Min(l.Primeiro, ultimoGuardado + 1));
            ultimoGuardado = Math.Max(ultimoGuardado, l.Ultimo);
            Linhas.Add(l);
        }

        int A()
        {
            return p < d.Length ? d[p++] : 0;
        }

        void Pular(long quantidade)
        {
            p = (int)Math.Min(d.Length, p + Math.Max(0, quantidade));
        }

        void PularAteNulo()
        {
            while (p < d.Length && d[p] != 0) p++;
            if (p < d.Length) p++;
        }

        static string Ligado(int n)
        {
            return (n % 48) != 0 ? "ligado" : "desligado";
        }

        char LerUtf8(byte b)
        {
            int extras = b >= 0xF0 ? 3 : b >= 0xE0 ? 2 : b >= 0xC0 ? 1 : 0;
            int inicio = p - 1;
            int fim = Math.Min(d.Length, p + extras);
            while (p < fim && (d[p] & 0xC0) == 0x80) p++;
            string s = Encoding.UTF8.GetString(d, inicio, p - inicio);
            return s.Length > 0 ? s[0] : '?';
        }

        void Esc(int ini)
        {
            if (p >= d.Length) { Registrar(ini, "ESC incompleto no fim do arquivo"); return; }
            byte c = d[p++];
            if (Bema && EscBematech(ini, c)) return;
            if (modelo == Modelo.Daruma && EscDaruma(ini, c)) return;
            int n;
            switch ((char)c)
            {
                case '@':
                    estilo = new Estilo();
                    alinhamento = 0;
                    Registrar(ini, "ESC @  inicializa a impressora (estilo normal)");
                    break;
                case '!':
                    n = A();
                    estilo.FonteB = (n & 0x01) != 0;
                    estilo.Negrito = (n & 0x08) != 0;
                    estilo.Altura = (n & 0x10) != 0 ? 2 : 1;
                    estilo.Largura = (n & 0x20) != 0 ? 2 : 1;
                    estilo.Sublinhado = (n & 0x80) != 0;
                    Registrar(ini, "ESC ! " + n + "  modo: " + DescreverModo(n));
                    break;
                case 'E':
                    n = A();
                    estilo.Negrito = (n & 1) != 0;
                    Registrar(ini, "ESC E  negrito " + ((n & 1) != 0 ? "ligado" : "desligado"));
                    break;
                case 'G':
                    n = A();
                    estilo.Negrito = (n & 1) != 0;
                    Registrar(ini, "ESC G  batida dupla " + ((n & 1) != 0 ? "ligada" : "desligada"));
                    break;
                case '-':
                    n = A();
                    estilo.Sublinhado = (n % 48) != 0;
                    Registrar(ini, "ESC -  sublinhado " + Ligado(n));
                    break;
                case 'a':
                    n = A() % 48;
                    alinhamento = n > 2 ? 0 : n;
                    origemAlinhamento = emCurso;
                    if (atual.Vazia) Alinhar(atual);
                    Registrar(ini, "ESC a " + n + "  alinhamento: " + (alinhamento == 1 ? "centro" : alinhamento == 2 ? "direita" : "esquerda"));
                    break;
                case 't':
                    n = A();
                    DefinirTabela(n);
                    Registrar(ini, "ESC t " + n + "  página de código " + nomeTabela);
                    break;
                case 'M':
                    n = A() % 48;
                    estilo.FonteB = n == 1;
                    Registrar(ini, "ESC M  fonte " + (n == 1 ? "B (pequena)" : "A (normal)"));
                    break;
                case '2':
                    Registrar(ini, "ESC 2  espaçamento de linha padrão");
                    break;
                case '3':
                    n = A();
                    Registrar(ini, "ESC 3 " + n + "  espaçamento de linha de " + n + " pontos");
                    break;
                case 'd':
                    n = A();
                    for (int i = 0; i < n; i++) Avancar();
                    Registrar(ini, "ESC d " + n + "  avança " + n + " linha(s)");
                    break;
                case 'J':
                    n = A();
                    Avancar();
                    Registrar(ini, "ESC J " + n + "  avança " + n + " pontos");
                    break;
                case 'e':
                    n = A();
                    Registrar(ini, "ESC e " + n + "  recua o papel (ignorado)");
                    break;
                case 'p':
                    n = A(); A(); A();
                    Gaveta((n & 1) != 0 ? 2 : 1);
                    Registrar(ini, "ESC p " + n + "  pulso para abrir a gaveta" + ((n & 1) != 0 ? " 2" : ""));
                    break;
                case 'i':
                    Corte(true);
                    Registrar(ini, "ESC i  corte parcial");
                    break;
                case 'm':
                    Corte(true);
                    Registrar(ini, "ESC m  corte parcial");
                    break;
                case '{':
                    n = A();
                    Registrar(ini, "ESC {  impressão de cabeça para baixo " + Ligado(n) + " (não simulado)");
                    break;
                case 'V':
                    n = A();
                    Registrar(ini, "ESC V  rotação de 90° " + Ligado(n) + " (não simulado)");
                    break;
                case 'U':
                    n = A();
                    Registrar(ini, "ESC U  impressão unidirecional " + Ligado(n));
                    break;
                case 'R':
                    n = A();
                    Registrar(ini, "ESC R " + n + "  conjunto de caracteres internacional");
                    break;
                case 'r':
                    n = A();
                    Registrar(ini, "ESC r " + n + "  cor de impressão");
                    break;
                case 'c':
                    A(); A();
                    Registrar(ini, "ESC c  configuração de painel/sensor");
                    break;
                case 'B':
                    n = A(); A();
                    Bipe();
                    Registrar(ini, "ESC B " + n + "  bipe" + (n > 1 ? " (" + n + " vezes)" : ""));
                    break;
                case '$':
                    A(); A();
                    Registrar(ini, "ESC $  posição absoluta (ignorado)");
                    break;
                case '\\':
                    A(); A();
                    Registrar(ini, "ESC \\  posição relativa (ignorado)");
                    break;
                case 'D':
                    PularAteNulo();
                    Registrar(ini, "ESC D  define tabulações");
                    break;
                case '*':
                    {
                        int m = A();
                        int k = A() + A() * 256;
                        ImagemEmColunas(m, k);
                        Registrar(ini, "ESC * " + m + "  imagem em bits (" + k + " colunas)");
                    }
                    break;
                case 'S':
                    Registrar(ini, "ESC S  modo padrão");
                    break;
                case '4':
                    estilo.Italico = true;
                    Registrar(ini, "ESC 4  itálico ligado (Diebold)");
                    break;
                case '5':
                    estilo.Italico = false;
                    Registrar(ini, "ESC 5  itálico desligado (Diebold)");
                    break;
                case 'L':
                    Registrar(ini, "ESC L  modo página (não simulado)");
                    break;
                case (char)0xC7:
                    Registrar(ini, "ESC 0xC7  pede a versão do firmware (Daruma)");
                    break;
                case (char)0xC3:
                    Registrar(ini, "ESC 0xC3  pede o modelo da impressora (Daruma)");
                    break;
                case (char)0xE5:
                    Registrar(ini, "ESC 0xE5  pede a configuração: guilhotina, colunas e página de código (Daruma)");
                    break;
                case '(':
                    {
                        int fn = A();
                        Pular(A() + A() * 256);
                        if (fn == 'A')
                            Bipe();
                        Registrar(ini, "ESC ( " + NomeByte((byte)fn) + (fn == 'A' ? "  bipe" : "  função estendida"));
                    }
                    break;
                default:
                    Registrar(ini, "ESC " + NomeByte(c) + "  comando não reconhecido");
                    break;
            }
        }

        bool EscBematech(int ini, byte c)
        {
            int n;
            switch (c)
            {
                case (byte)'E':
                    estilo.Negrito = true;
                    Registrar(ini, "ESC E  negrito ligado");
                    return true;
                case (byte)'F':
                    estilo.Negrito = false;
                    Registrar(ini, "ESC F  negrito desligado");
                    return true;
                case (byte)'W':
                    n = A();
                    estilo.Largura = (n % 48) != 0 ? 2 : 1;
                    Registrar(ini, "ESC W " + n + "  expandido " + Ligado(n));
                    return true;
                case (byte)'d':
                    n = A();
                    estilo.Altura = (n % 48) != 0 ? 2 : 1;
                    Registrar(ini, "ESC d " + n + "  altura dupla " + Ligado(n));
                    return true;
                case (byte)'4':
                    estilo.Italico = true;
                    Registrar(ini, "ESC 4  itálico ligado");
                    return true;
                case (byte)'5':
                    estilo.Italico = false;
                    Registrar(ini, "ESC 5  itálico desligado");
                    return true;
                case 0x0F:
                    estilo.FonteB = true;
                    Registrar(ini, "ESC SI  condensado ligado");
                    return true;
                case (byte)'H':
                    estilo.FonteB = false;
                    Registrar(ini, "ESC H  condensado desligado");
                    return true;
                case (byte)'w':
                    Corte(false);
                    Registrar(ini, "ESC w  corte total");
                    return true;
                case (byte)'m':
                    Corte(true);
                    Registrar(ini, "ESC m  corte parcial");
                    return true;
                case (byte)'t':
                    n = A();
                    if (n == 2) DefinirTabelaPorCodigo(850, "CP850");
                    else if (n == 3) DefinirTabelaPorCodigo(437, "CP437");
                    else if (n == 4) DefinirTabelaPorCodigo(860, "CP860");
                    else if (n == 8) { utf8 = true; nomeTabela = "UTF-8"; }
                    else nomeTabela = "tabela " + n + " (desconhecida)";
                    if (n != 8) utf8 = false;
                    Registrar(ini, "ESC t " + n + "  página de código " + nomeTabela);
                    return true;
                case (byte)'v':
                    if (modelo == Modelo.Elgin) A();
                    A();
                    Gaveta(1);
                    Registrar(ini, "ESC v  abre a gaveta");
                    return true;
                case 0x80:
                    A();
                    Gaveta(2);
                    Registrar(ini, "ESC 0x80  abre a gaveta 2");
                    return true;
                case (byte)'(':
                    {
                        int fn = A();
                        Pular(A() + A() * 256);
                        if (fn == 'A')
                            Bipe();
                        Registrar(ini, "ESC ( " + NomeByte((byte)fn) + (fn == 'A' ? "  bipe" : "  função estendida"));
                    }
                    return true;
            }
            return false;
        }

        bool EscDaruma(int ini, byte c)
        {
            int n;
            switch (c)
            {
                case (byte)'E':
                    estilo.Negrito = true;
                    Registrar(ini, "ESC E  negrito ligado");
                    return true;
                case (byte)'F':
                    estilo.Negrito = false;
                    Registrar(ini, "ESC F  negrito desligado");
                    return true;
                case (byte)'W':
                    n = A();
                    estilo.Largura = (n % 48) != 0 ? 2 : 1;
                    Registrar(ini, "ESC W " + n + "  expandido " + Ligado(n));
                    return true;
                case (byte)'w':
                    n = A();
                    estilo.Altura = (n % 48) != 0 ? 2 : 1;
                    Registrar(ini, "ESC w " + n + "  altura dupla " + Ligado(n));
                    return true;
                case (byte)'4':
                    n = A();
                    estilo.Italico = (n % 48) != 0;
                    Registrar(ini, "ESC 4 " + n + "  itálico " + Ligado(n));
                    return true;
                case 0x0F:
                    estilo.FonteB = true;
                    Registrar(ini, "ESC SI  condensado ligado");
                    return true;
                case (byte)'j':
                    n = A() % 48;
                    alinhamento = n > 2 ? 0 : n;
                    origemAlinhamento = emCurso;
                    if (atual.Vazia) Alinhar(atual);
                    Registrar(ini, "ESC j " + n + "  alinhamento: " + (alinhamento == 1 ? "centro" : alinhamento == 2 ? "direita" : "esquerda"));
                    return true;
                case (byte)'m':
                    Corte(false);
                    Registrar(ini, "ESC m  corte");
                    return true;
                case (byte)'p':
                    Gaveta(1);
                    Registrar(ini, "ESC p  abre a gaveta");
                    return true;
                case (byte)'b':
                    {
                        int tipo = A();
                        int largura = A();
                        int altura = A();
                        int legenda = A();
                        byte[] dados = LerAteNulo();
                        int salvoHri = hriPosicao;
                        hriPosicao = legenda != 0 ? 2 : 0;
                        int[] mapa = { -1, 67, 68, -1, 70, 73, 69, 72, 65, 71 };
                        int epson = tipo >= 0 && tipo < mapa.Length ? mapa[tipo] : -1;
                        string nome = DesenharBarras(epson, dados, Math.Max(2, Math.Min(5, largura)), Math.Max(50, Math.Min(200, altura)));
                        hriPosicao = salvoHri;
                        Registrar(ini, "ESC b  código de barras " + nome + ": " + Resumir(Texto(dados), 40));
                    }
                    return true;
                case 0x81:
                    {
                        int tamanho = A() + A() * 256;
                        int inicio = p;
                        Pular(tamanho);
                        int modulo = tamanho > 0 && inicio < d.Length ? d[inicio] : 5;
                        int nivel = tamanho > 1 && inicio + 1 < d.Length ? NivelQr(d[inicio + 1], 1) : 1;
                        byte[] dados = Fatia(inicio + 2, tamanho - 2);
                        DesenharQr(dados, Math.Max(3, Math.Min(7, modulo)), nivel);
                        Registrar(ini, "ESC 0x81  QR code: " + Resumir(Texto(dados), 60));
                    }
                    return true;
                case 0xC6:
                    Pular(40);
                    Registrar(ini, "ESC 0xC6  configuração da Daruma");
                    return true;
            }
            return false;
        }

        void Gs(int ini)
        {
            if (p >= d.Length) { Registrar(ini, "GS incompleto no fim do arquivo"); return; }
            byte c = d[p++];
            int n;
            switch ((char)c)
            {
                case '!':
                    n = A();
                    estilo.Largura = ((n >> 4) & 7) + 1;
                    estilo.Altura = (n & 7) + 1;
                    Registrar(ini, "GS ! " + n + "  tamanho: largura " + estilo.Largura + "x, altura " + estilo.Altura + "x");
                    break;
                case 'B':
                    n = A();
                    estilo.Invertido = (n & 1) != 0;
                    Registrar(ini, "GS B  impressão invertida (branco no preto) " + ((n & 1) != 0 ? "ligada" : "desligada"));
                    break;
                case 'V':
                    {
                        int m = A();
                        bool parcial = m == 1 || m == 49 || m == 66;
                        if (m == 65 || m == 66) A();
                        Corte(parcial);
                        Registrar(ini, "GS V  " + (parcial ? "corte parcial" : "corte total"));
                    }
                    break;
                case 'k':
                    {
                        int m = A();
                        if (Bema && m == 'Q')
                        {
                            int nivel = A();
                            int modulo = A();
                            A(); A();
                            int tamanho = A() + A() * 256;
                            byte[] dados = Fatia(p, tamanho);
                            Pular(tamanho);
                            DesenharQr(dados, modulo == 0 ? 4 : Math.Max(1, Math.Min(16, modulo)), Math.Max(0, Math.Min(3, nivel)));
                            Registrar(ini, "GS k Q  QR code (Bematech): " + Resumir(Texto(dados), 60));
                            break;
                        }
                        if (modelo == Modelo.Elgin && m == 11)
                        {
                            byte[] bruto = LerAteNulo();
                            int nivel = bruto.Length > 0 ? NivelQr(bruto[0], 0) : 0;
                            int virgula = Array.IndexOf(bruto, (byte)',');
                            byte[] dados = virgula >= 0 && virgula < 4 ? Fatia(bruto, virgula + 1) : bruto;
                            DesenharQr(dados, qrModulo, nivel);
                            Registrar(ini, "GS k 11  QR code (Elgin): " + Resumir(Texto(dados), 60));
                            break;
                        }
                        byte[] codigo = m <= 6 ? LerAteNulo() : LerTamanho(A());
                        string nome = DesenharBarras(m <= 6 ? m + 65 : m, codigo, barrasModulo, barrasAltura);
                        Registrar(ini, "GS k " + m + "  código de barras " + nome + ": " + Resumir(Texto(codigo), 40));
                    }
                    break;
                case '(':
                    {
                        int fn = A();
                        int tamanho = A() + A() * 256;
                        int inicio = p;
                        Pular(tamanho);
                        if (fn == 'k' && tamanho >= 2 && inicio + 1 < d.Length && d[inicio] == 49)
                        {
                            int sub = d[inicio + 1];
                            int arg = inicio + 2 < d.Length && tamanho > 2 ? d[inicio + 2] : 0;
                            if (sub == 80 && tamanho > 3)
                            {
                                bytesQr = Fatia(inicio + 3, tamanho - 3);
                                dadosQr = Texto(bytesQr);
                                Registrar(ini, "GS ( k  grava os dados do QR code: " + Resumir(dadosQr, 60));
                            }
                            else if (sub == 81)
                            {
                                if (bytesQr == null || bytesQr.Length == 0)
                                    Aviso("[QR code sem dados]");
                                else
                                    DesenharQr(bytesQr, qrModulo, qrNivel);
                                Registrar(ini, "GS ( k  imprime o QR code");
                            }
                            else if (sub == 67)
                            {
                                qrModulo = Math.Max(1, Math.Min(16, arg));
                                Registrar(ini, "GS ( k  tamanho do módulo do QR code: " + qrModulo);
                            }
                            else if (sub == 69)
                            {
                                qrNivel = Math.Max(0, Math.Min(3, arg - 48));
                                Registrar(ini, "GS ( k  correção de erro do QR code: " + "LMQH"[qrNivel]);
                            }
                            else
                                Registrar(ini, "GS ( k  configuração do QR code");
                        }
                        else if (fn != 'L' || !GraficoDaMemoria(ini, "GS ( L", inicio, tamanho))
                            Registrar(ini, "GS ( " + NomeByte((byte)fn) + "  função estendida (" + tamanho + " bytes)");
                    }
                    break;
                case 'v':
                    {
                        A();
                        int m = A();
                        int x = A() + A() * 256;
                        int y = A() + A() * 256;
                        ImagemRaster(x, y, m);
                        Registrar(ini, "GS v 0  imagem raster de " + (x * 8) + " x " + y + " pontos");
                    }
                    break;
                case '8':
                    {
                        int fn = A();
                        if (fn == 'L')
                        {
                            long tamanho = A() + ((long)A() << 8) + ((long)A() << 16) + ((long)A() << 24);
                            int inicio = p;
                            Pular(tamanho);
                            if (GraficoDaMemoria(ini, "GS 8 L", inicio, tamanho))
                                break;
                        }
                        Aviso("[imagem]");
                        Registrar(ini, "GS 8  imagem");
                    }
                    break;
                case '*':
                    {
                        int x = A();
                        int y = A();
                        Pular((long)x * y * 8);
                        Registrar(ini, "GS *  define imagem para download");
                    }
                    break;
                case '/':
                    A();
                    Aviso("[imagem]");
                    Registrar(ini, "GS /  imprime imagem gravada");
                    break;
                case 'L':
                    A(); A();
                    Registrar(ini, "GS L  margem esquerda");
                    break;
                case 'o':
                    A();
                    n = A();
                    A(); A();
                    if (n > 0) qrModulo = Math.Min(16, n);
                    Registrar(ini, "GS o  configuração do QR code (Elgin), módulo " + n);
                    break;
                case (char)0xF9:
                    n = A();
                    if (n == 39)
                    {
                        int m = A();
                        Registrar(ini, "GS 0xF9 ' " + m + "  pede " + InformacaoBematech(m) + " (Bematech)");
                    }
                    else if (n == 'C')
                    {
                        A();
                        Registrar(ini, "GS 0xF9 C  pede o conjunto de comandos em uso, ESC/Bema ou ESC/POS (Bematech)");
                    }
                    else if (n == ')')
                    {
                        A();
                        Registrar(ini, "GS 0xF9 )  imprime a configuração (Bematech)");
                    }
                    else
                    {
                        if (n == 32) A();
                        Registrar(ini, "GS 0xF9  configuração da Bematech");
                    }
                    break;
                case (char)0xF8:
                    n = A();
                    Registrar(ini, "GS 0xF8 " + NomeByte((byte)n) + (n == '1'
                        ? "  pedido de status estendido: 5 bytes com papel, tampa, gaveta, guilhotina e erros (Bematech)"
                        : "  pedido de status (Bematech)"));
                    break;
                case (char)0x05:
                    Registrar(ini, "GS ENQ  pedido de status de papel, tampa e gaveta (Daruma)");
                    break;
                case 'W':
                    A(); A();
                    Registrar(ini, "GS W  largura da área de impressão");
                    break;
                case 'P':
                    A(); A();
                    Registrar(ini, "GS P  unidades de movimento");
                    break;
                case 'H':
                    n = A();
                    hriPosicao = n % 48 <= 3 ? n % 48 : 0;
                    Registrar(ini, "GS H " + n + "  texto do código de barras: " + new[] { "não imprime", "acima", "abaixo", "acima e abaixo" }[hriPosicao]);
                    break;
                case 'h':
                    n = A();
                    barrasAltura = Math.Max(1, n);
                    Registrar(ini, "GS h " + n + "  altura do código de barras: " + barrasAltura + " pontos");
                    break;
                case 'w':
                    n = A();
                    barrasModulo = Math.Max(1, Math.Min(6, n));
                    Registrar(ini, "GS w " + n + "  largura do módulo do código de barras");
                    break;
                case 'f':
                    n = A();
                    hriFonteB = n % 48 == 1;
                    Registrar(ini, "GS f " + n + "  fonte do texto do código de barras: " + (hriFonteB ? "B" : "A"));
                    break;
                case 'b':
                    n = A();
                    Registrar(ini, "GS b " + n + "  suavização " + Ligado(n));
                    break;
                case 'a':
                    n = A();
                    Registrar(ini, "GS a " + n + "  status automático " + (n == 0 ? "desligado" : "ligado"));
                    break;
                case 'r':
                    n = A();
                    Registrar(ini, "GS r " + n + "  pede o status " + (n % 48 == 2 ? "da gaveta" : "do papel"));
                    break;
                case 'I':
                    n = A();
                    Registrar(ini, "GS I " + n + "  pede " + IdentificacaoEpson(n));
                    break;
                default:
                    Registrar(ini, "GS " + NomeByte(c) + "  comando não reconhecido");
                    break;
            }
        }

        void Fs(int ini)
        {
            if (p >= d.Length) { Registrar(ini, "FS incompleto no fim do arquivo"); return; }
            byte c = d[p++];
            switch ((char)c)
            {
                case 'p':
                    {
                        int n = A();
                        int m = A();
                        int ex = (m & 1) != 0 ? 2 : 1;
                        int ey = (m & 2) != 0 ? 2 : 1;
                        LogoDaMemoria("fs" + n, "logotipo " + n, ex, ey);
                        Registrar(ini, "FS p " + n + " " + m + "  imprime o logotipo " + n + " gravado na impressora" + DescreverEscala(ex, ey));
                    }
                    break;
                case '.':
                    Registrar(ini, "FS .  desliga o modo de caracteres orientais");
                    break;
                case '&':
                    Registrar(ini, "FS &  liga o modo de caracteres orientais");
                    break;
                case 'C':
                    A();
                    Registrar(ini, "FS C  codificação de caracteres orientais");
                    break;
                default:
                    Registrar(ini, "FS " + NomeByte(c) + "  comando não reconhecido");
                    break;
            }
        }

        void Dle(int ini)
        {
            if (p >= d.Length) { Registrar(ini, "DLE incompleto no fim do arquivo"); return; }
            byte c = d[p++];
            if (c == 0x04)
            {
                int n = A();
                string[] tipos = { "da impressora", "off-line (tampa, papel parado)", "de erro", "do sensor de papel" };
                Registrar(ini, "DLE EOT " + n + "  pedido de status " + (n >= 1 && n <= 4 ? tipos[n - 1] : "em tempo real"));
            }
            else if (c == 0x05)
            {
                int n = A();
                Registrar(ini, "DLE ENQ " + n + "  pede para a impressora se recuperar de erro");
            }
            else if (c == 0x14)
            {
                // DLE DC4 fn: 1 = pulso da gaveta (m t), 3 = bipe (a n r t1 t2),
                // 2 = desligar (a b), 7 = status (m), 8 = limpar a memória (7 bytes).
                int fn = A();
                if (fn == 1)
                {
                    int m = A(); A();
                    Gaveta((m & 1) != 0 ? 2 : 1);
                    Registrar(ini, "DLE DC4 1  pulso em tempo real para abrir a gaveta" + ((m & 1) != 0 ? " 2" : ""));
                }
                else if (fn == 3)
                {
                    Pular(5);
                    Bipe();
                    Registrar(ini, "DLE DC4 3  bipe em tempo real");
                }
                else
                {
                    Pular(fn == 7 ? 1 : fn == 8 ? 7 : 2);
                    Registrar(ini, "DLE DC4 " + fn + "  comando em tempo real");
                }
            }
            else
                Registrar(ini, "DLE " + NomeByte(c) + "  comando não reconhecido");
        }

        // GS ( L e GS 8 L com m = 48 e fn = 69: imprime o gráfico gravado na memória
        // (NV) com os códigos kc1 kc2 e a escala x y. É o comando novo do logotipo no ACBr.
        bool GraficoDaMemoria(int ini, string nomeComando, int inicio, long tamanho)
        {
            if (tamanho < 6 || inicio + 5 >= d.Length || d[inicio] != 48 || d[inicio + 1] != 69)
                return false;
            int kc1 = d[inicio + 2];
            int kc2 = d[inicio + 3];
            int ex = d[inicio + 4] == 2 ? 2 : 1;
            int ey = d[inicio + 5] == 2 ? 2 : 1;
            string nome = "logotipo " + kc1 + "/" + kc2;
            LogoDaMemoria("gs" + kc1.ToString("X2") + kc2.ToString("X2"), nome, ex, ey);
            Registrar(ini, nomeComando + "  imprime o " + nome + " gravado na impressora (códigos " + kc1 + " e " + kc2 + ")" + DescreverEscala(ex, ey));
            return true;
        }

        static string DescreverEscala(int ex, int ey)
        {
            if (ex == 2 && ey == 2) return ", tamanho quádruplo";
            if (ex == 2) return ", largura dupla";
            if (ey == 2) return ", altura dupla";
            return "";
        }

        // No lugar do logotipo gravado na impressora, mostra a imagem escolhida para ele
        // (Logos), ou um aviso quando não há imagem.
        void LogoDaMemoria(string chave, string nome, int ex, int ey)
        {
            string falha;
            bool[,] imagem = Logos.Imagem(chave, ex, ey, larguraPapel, out falha);
            if (imagem == null)
                Aviso("[" + nome + " gravado na impressora" + (falha != null ? ": " + falha : "") + "]");
            else
                AdicionarImagem(imagem, RecuoParaGrafico(), "[" + nome + " da memória]");
            Linha l = Linhas[Linhas.Count - 1];
            l.Logo = chave;
            l.LogoNome = nome;
        }

        string DescreverEnq()
        {
            if (modelo == Modelo.Bematech)
                return "ENQ  pedido de status: on-line, papel, gaveta e cabeça (Bematech)";
            if (modelo == Modelo.Daruma)
                return "ENQ  pedido de status: on-line, papel, tampa e erro (Daruma)";
            return "ENQ  pedido de status da Bematech ou da Daruma (sem resposta neste modelo)";
        }

        static string InformacaoBematech(int n)
        {
            switch (n % 48)
            {
                case 0: return "o código do produto";
                case 1: return "o número de série";
                case 2: return "a data de fabricação";
                case 3: return "a versão do firmware";
                case 5: return "a data e hora de fabricação";
                case 8: return "o tipo de interface";
                default: return "uma informação da impressora";
            }
        }

        static string IdentificacaoEpson(int n)
        {
            switch (n)
            {
                case 1: case 49: return "o código do modelo";
                case 2: case 50: return "o tipo da impressora";
                case 3: case 51: return "a versão do firmware (código)";
                case 65: return "a versão do firmware";
                case 66: return "o fabricante";
                case 67: return "o nome do modelo";
                case 68: return "o número de série";
                case 69: return "o tipo de fonte";
                default: return "a identificação da impressora";
            }
        }

        static string DescreverModo(int n)
        {
            List<string> partes = new List<string>();
            if ((n & 0x01) != 0) partes.Add("fonte B");
            if ((n & 0x08) != 0) partes.Add("negrito");
            if ((n & 0x10) != 0) partes.Add("altura dupla");
            if ((n & 0x20) != 0) partes.Add("largura dupla");
            if ((n & 0x80) != 0) partes.Add("sublinhado");
            return partes.Count == 0 ? "normal" : string.Join(", ", partes.ToArray());
        }

        static string NomeByte(byte c)
        {
            if (c >= 0x21 && c < 0x7F)
                return ((char)c).ToString() + " (0x" + c.ToString("X2") + ")";
            return "0x" + c.ToString("X2");
        }

        static string Resumir(string texto, int maximo)
        {
            return texto.Length <= maximo ? texto : texto.Substring(0, maximo) + "…";
        }

        static int CodigoPagina(int n)
        {
            switch (n)
            {
                case 0: return 437;
                case 2: return 850;
                case 3: return 860;
                case 4: return 863;
                case 5: return 865;
                case 16: return 1252;
                case 17: return 866;
                case 19: return 858;
                default: return -1;
            }
        }

        void DefinirTabelaPorCodigo(int cp, string nome)
        {
            Encoding e = Encoding.GetEncoding(cp);
            tabela = new char[256];
            for (int i = 0; i < 256; i++)
            {
                string s = e.GetString(new byte[] { (byte)i });
                tabela[i] = s.Length > 0 ? s[0] : '?';
            }
            nomeTabela = nome;
        }

        void DefinirTabela(int n)
        {
            utf8 = false;
            int cp = CodigoPagina(n);
            Encoding e;
            try
            {
                e = Encoding.GetEncoding(cp < 0 ? 1252 : cp);
            }
            catch (Exception)
            {
                e = Encoding.GetEncoding(1252);
                cp = -1;
            }
            tabela = new char[256];
            for (int i = 0; i < 256; i++)
            {
                string s = e.GetString(new byte[] { (byte)i });
                tabela[i] = s.Length > 0 ? s[0] : '?';
            }
            nomeTabela = cp < 0 ? "tabela " + n + " (desconhecida, exibindo como 1252)" : "CP" + cp;
        }

        string Decodificar(int inicio, int tamanho)
        {
            StringBuilder sb = new StringBuilder();
            int fim = Math.Min(d.Length, inicio + tamanho);
            for (int i = inicio; i < fim; i++)
                sb.Append(d[i] >= 0x20 ? tabela[d[i]] : ' ');
            return sb.ToString();
        }

        void Caractere(int ini, char c)
        {
            if (textoPendente.Length == 0)
                inicioTexto = ini;
            emCurso = Comandos.Count;
            textoPendente.Append(c);
            AdicionarNaLinha(c);
        }

        void AdicionarNaLinha(char c)
        {
            int w = estilo.LarguraPontos;
            if (!atual.Vazia && atual.Pontos + w > larguraPapel)
                NovaLinha();
            if (atual.Vazia)
                Alinhar(atual);
            Tocar(atual);
            int[] origens = OrigensDoEstilo();
            Trecho ultimo = atual.Trechos.Count > 0 ? atual.Trechos[atual.Trechos.Count - 1] : null;
            if (ultimo == null || !ultimo.Estilo.Igual(estilo) || !MesmasOrigens(ultimo.Origens, origens))
            {
                ultimo = new Trecho();
                ultimo.Estilo = estilo.Copia();
                ultimo.Origens = origens;
                atual.Trechos.Add(ultimo);
            }
            ultimo.Texto.Append(c);
            atual.Pontos += w;
        }

        static bool MesmasOrigens(int[] a, int[] b)
        {
            if (a == null || b == null)
                return a == b;
            if (a.Length != b.Length)
                return false;
            for (int i = 0; i < a.Length; i++)
                if (a[i] != b[i])
                    return false;
            return true;
        }

        void Tabular()
        {
            int coluna = atual.Pontos / 12;
            int espacos = 8 - (coluna % 8);
            for (int i = 0; i < espacos; i++)
                AdicionarNaLinha(' ');
        }

        byte[] LerAteNulo()
        {
            int inicio = p;
            while (p < d.Length && d[p] != 0) p++;
            byte[] r = Fatia(inicio, p - inicio);
            if (p < d.Length) p++;
            return r;
        }

        byte[] LerTamanho(int tamanho)
        {
            byte[] r = Fatia(p, tamanho);
            Pular(tamanho);
            return r;
        }

        byte[] Fatia(int inicio, int tamanho)
        {
            int fim = Math.Min(d.Length, inicio + Math.Max(0, tamanho));
            if (inicio >= fim)
                return new byte[0];
            byte[] r = new byte[fim - inicio];
            Array.Copy(d, inicio, r, 0, r.Length);
            return r;
        }

        static byte[] Fatia(byte[] origem, int inicio)
        {
            byte[] r = new byte[Math.Max(0, origem.Length - inicio)];
            Array.Copy(origem, inicio, r, 0, r.Length);
            return r;
        }

        string Texto(byte[] dados)
        {
            StringBuilder sb = new StringBuilder();
            foreach (byte b in dados)
                sb.Append(b >= 0x20 ? tabela[b] : ' ');
            return sb.ToString();
        }

        static int NivelQr(byte b, int padrao)
        {
            switch ((char)b)
            {
                case 'L': return 0;
                case 'M': return 1;
                case 'Q': return 2;
                case 'H': return 3;
                default: return padrao;
            }
        }

        string DesenharBarras(int tipo, byte[] dados, int modulo, int altura)
        {
            string digitos = Encoding.ASCII.GetString(dados).Trim();
            string legenda;
            bool[] barras;
            string nome;
            switch (tipo)
            {
                case 65: nome = "UPC-A"; barras = CodigoBarras.UpcA(digitos, out legenda); break;
                case 67: nome = "EAN-13"; barras = CodigoBarras.Ean13(digitos, out legenda); break;
                case 68: nome = "EAN-8"; barras = CodigoBarras.Ean8(digitos, out legenda); break;
                case 70: nome = "ITF"; barras = CodigoBarras.Itf25(digitos, out legenda); break;
                case 73: nome = "CODE128"; barras = CodigoBarras.Code128(dados, out legenda); break;
                case 66: nome = "UPC-E"; barras = CodigoBarras.UpcE(digitos, out legenda); break;
                case 69: nome = "CODE39"; barras = CodigoBarras.Code39(dados, out legenda); break;
                case 71: nome = "CODABAR"; barras = CodigoBarras.Codabar(dados, out legenda); break;
                case 72: nome = "CODE93"; barras = CodigoBarras.Code93(dados, out legenda); break;
                default: nome = "tipo " + tipo; barras = null; legenda = null; break;
            }

            if (barras == null)
            {
                Aviso("[código de barras " + nome + ": " + Resumir(Texto(dados), 40) + "]");
                return nome;
            }

            int largura = barras.Length * modulo;
            bool[,] imagem = new bool[largura, altura];
            for (int x = 0; x < largura; x++)
                if (barras[x / modulo])
                    for (int y = 0; y < altura; y++)
                        imagem[x, y] = true;

            int recuo = RecuoParaGrafico();
            if (hriPosicao == 1 || hriPosicao == 3)
                TextoHri(legenda, largura, recuo);
            AdicionarImagem(imagem, recuo, "[código de barras " + nome + ": " + Texto(dados).Trim() + "]");
            if (hriPosicao == 2 || hriPosicao == 3)
                TextoHri(legenda, largura, recuo);
            return nome;
        }

        void DesenharQr(byte[] dados, int modulo, int nivel)
        {
            bool[,] matriz = dados.Length == 0 ? null : QrCode.Gerar(dados, nivel);
            if (matriz == null)
            {
                Aviso("[QR code: " + Resumir(Texto(dados), 60) + "]");
                return;
            }
            int n = matriz.GetLength(0);
            bool[,] imagem = new bool[n * modulo, n * modulo];
            for (int x = 0; x < n * modulo; x++)
                for (int y = 0; y < n * modulo; y++)
                    imagem[x, y] = matriz[x / modulo, y / modulo];
            AdicionarImagem(imagem, RecuoParaGrafico(), "[QR code: " + Texto(dados).Trim() + "]");
        }

        void ImagemRaster(int bytesLinha, int linhas, int m)
        {
            int escalaX = (m & 1) != 0 ? 2 : 1;
            int escalaY = (m & 2) != 0 ? 2 : 1;
            int largura = bytesLinha * 8;
            if (largura <= 0 || linhas <= 0 || (long)largura * linhas > 4000000)
            {
                Pular((long)bytesLinha * linhas);
                Aviso("[imagem " + largura + " x " + linhas + " pontos]");
                return;
            }
            bool[,] imagem = new bool[largura * escalaX, linhas * escalaY];
            for (int y = 0; y < linhas; y++)
                for (int bx = 0; bx < bytesLinha; bx++)
                {
                    int i = p + y * bytesLinha + bx;
                    int b = i < d.Length ? d[i] : 0;
                    for (int bit = 0; bit < 8; bit++)
                        if ((b & (0x80 >> bit)) != 0)
                            Preencher(imagem, (bx * 8 + bit) * escalaX, y * escalaY, escalaX, escalaY);
                }
            Pular((long)bytesLinha * linhas);
            AdicionarImagem(imagem, RecuoParaGrafico(), "[imagem " + largura + " x " + linhas + " pontos]");
        }

        void ImagemEmColunas(int m, int colunas)
        {
            int bytesColuna = m == 32 || m == 33 ? 3 : 1;
            int escalaX = m == 0 || m == 32 ? 2 : 1;
            int escalaY = bytesColuna == 1 ? 3 : 1;
            if (colunas <= 0)
                return;
            bool[,] imagem = new bool[colunas * escalaX, bytesColuna * 8 * escalaY];
            for (int c = 0; c < colunas; c++)
                for (int k = 0; k < bytesColuna; k++)
                {
                    int i = p + c * bytesColuna + k;
                    int b = i < d.Length ? d[i] : 0;
                    for (int bit = 0; bit < 8; bit++)
                        if ((b & (0x80 >> bit)) != 0)
                            Preencher(imagem, c * escalaX, (k * 8 + bit) * escalaY, escalaX, escalaY);
                }
            Pular((long)colunas * bytesColuna);
            AdicionarImagem(imagem, RecuoParaGrafico(), "[imagem " + imagem.GetLength(0) + " x " + imagem.GetLength(1) + " pontos]");
            engolirAvanco = true;
        }

        static void Preencher(bool[,] imagem, int x, int y, int w, int h)
        {
            for (int i = 0; i < w; i++)
                for (int j = 0; j < h; j++)
                    if (x + i < imagem.GetLength(0) && y + j < imagem.GetLength(1))
                        imagem[x + i, y + j] = true;
        }

        int RecuoParaGrafico()
        {
            if (atual.Vazia)
                return 0;
            foreach (Trecho t in atual.Trechos)
                if (t.Texto.ToString().Trim().Length > 0)
                {
                    NovaLinha();
                    return 0;
                }
            int recuo = alinhamento == 0 ? atual.Pontos : 0;
            atual = new Linha();
            Alinhar(atual);
            return recuo;
        }

        void AdicionarImagem(bool[,] imagem, int recuo, string descricao)
        {
            FecharLinhaAtual();
            Linha l = new Linha();
            l.Tipo = TipoLinha.Imagem;
            l.Imagem = imagem;
            l.Descricao = descricao;
            Alinhar(l);
            l.Recuo = recuo;
            Guardar(l);
        }

        void TextoHri(string texto, int largura, int recuo)
        {
            if (string.IsNullOrEmpty(texto))
                return;
            FecharLinhaAtual();
            Estilo salvo = estilo;
            estilo = new Estilo();
            estilo.FonteB = hriFonteB;
            hri = true;
            foreach (char c in texto)
                AdicionarNaLinha(c);
            hri = false;
            atual.LarguraReferencia = largura;
            atual.Recuo = recuo;
            NovaLinha();
            estilo = salvo;
        }

        void AvancarLinha()
        {
            if (engolirAvanco && atual.Vazia)
            {
                engolirAvanco = false;
                return;
            }
            engolirAvanco = false;
            Avancar();
        }

        void Avancar()
        {
            Tocar(atual);
            NovaLinha();
        }

        void NovaLinha()
        {
            Guardar(atual);
            atual = new Linha();
            Alinhar(atual);
        }

        void FecharLinhaAtual()
        {
            if (!atual.Vazia)
                NovaLinha();
        }

        void Corte(bool parcial)
        {
            FecharLinhaAtual();
            Linha l = new Linha();
            l.Tipo = TipoLinha.Corte;
            l.Aviso = parcial ? "corte parcial" : "corte total";
            LinhasDeCorte.Add(Linhas.Count);
            FimDosCortes.Add(p);
            Guardar(l);
        }

        // Abrir a gaveta e bipar aparecem como aviso na prévia e ficam marcados
        // para a lista de impressões e a barra de status.
        void Gaveta(int qual)
        {
            AbreGaveta = true;
            Aviso(qual == 2 ? "[abre a gaveta 2]" : "[abre a gaveta]");
            Linhas[Linhas.Count - 1].AbreGaveta = true;
        }

        void Bipe()
        {
            Bipa = true;
            Aviso("[bipe]");
            Linhas[Linhas.Count - 1].Bipa = true;
        }

        // Texto curto para a barra de status, ou "" quando não abre a gaveta nem bipa.
        public static string DescreverSinais(bool abreGaveta, bool bipa)
        {
            if (abreGaveta && bipa) return "abre a gaveta e bipa";
            if (abreGaveta) return "abre a gaveta";
            if (bipa) return "bipa";
            return "";
        }

        void Aviso(string texto)
        {
            FecharLinhaAtual();
            Linha l = new Linha();
            l.Tipo = TipoLinha.Aviso;
            l.Aviso = texto;
            Alinhar(l);
            Guardar(l);
        }

        void FecharTexto()
        {
            if (textoPendente.Length == 0)
                return;
            Comando c = new Comando();
            c.Posicao = inicioTexto;
            c.Bytes = textoPendente.Length + " byte(s)";
            c.Significado = "texto: \"" + textoPendente + "\"";
            Comandos.Add(c);
            textoPendente.Clear();
        }

        void Registrar(int ini, string significado)
        {
            FecharTexto();
            Comando c = new Comando();
            c.Posicao = ini;
            c.Bytes = Hex(ini, p);
            c.Significado = significado;
            Comandos.Add(c);
        }

        string Hex(int inicio, int fim)
        {
            StringBuilder sb = new StringBuilder();
            int limite = Math.Min(fim, inicio + 12);
            for (int i = inicio; i < limite; i++)
            {
                if (sb.Length > 0) sb.Append(' ');
                sb.Append(d[i].ToString("X2"));
            }
            if (fim > limite)
                sb.Append(" … (+" + (fim - limite) + ")");
            return sb.ToString();
        }
    }
}
