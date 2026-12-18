# Visualizador ESC/POS

Mostra na tela como uma impressora térmica imprimiria um arquivo com comandos ESC/POS, como o arquivo gerado pelo ACBr quando a porta da impressora é um caminho de arquivo (por exemplo `C:\impressao.prn`).

## Como usar

- Abra `bin\VisualizadorEscPos.exe` e clique em **Abrir arquivo...** (ou Ctrl+O), ou arraste os arquivos para dentro da janela.
- Também dá para soltar os arquivos em cima do `.exe`, ou usar **Abrir com** no Windows.
- Cada arquivo abre na sua aba. Para fechar uma aba, use o **X** dela, o botão do meio do mouse ou Ctrl+W; Ctrl+Tab troca de aba. Arraste uma aba para mudar a ordem. Uma bolinha verde marca a aba que recebeu impressão nova.
- **Modelo**: escolha o mesmo modelo configurado na impressora do Lógica. EPSON e DIEBOLD usam *Epson e compatíveis*; BEMATECH, ELGIN e DARUMA têm opção própria. TEXTO é texto puro e aparece certo em qualquer modelo. NENHUM não gera arquivo.
- **Atualizar sozinho** (ligado por padrão): a cada nova impressão o ACBr regrava o arquivo e a tela recarrega.
- **F5** recarrega na hora. Modelo, colunas, zoom e *Atualizar sozinho* valem para a aba aberta.
- O programa lembra o modelo e as colunas que você escolheu para cada arquivo: ao abrir o mesmo arquivo de novo, ele já vem com eles. Um arquivo que nunca teve a escolha mudada abre com o que estiver selecionado na barra. Ficam guardados os 200 arquivos mais recentes em `%APPDATA%\VisualizadorEscPos\arquivos.ini`.
- **Colunas**: largura do papel em caracteres da fonte normal (48 para 80 mm, 32 para 58 mm).
- **Zoom** fica no canto da barra de status; também funciona com Ctrl + roda do mouse, Ctrl + / Ctrl − e Ctrl+0.
- O ícone de disquete grava a prévia em PNG, PDF ou texto. Veja [Salvar a prévia](#salvar-a-prévia).
- **Comandos** (canto direito da barra): abre ao lado da prévia a lista de cada comando, com a posição no arquivo, o significado e os bytes. **Impressão** volta a mostrar só a prévia. Arraste a divisória para mudar a largura da lista; ela fica guardada.

### Ligar o comando à linha do cupom

Com a lista de **Comandos** aberta, a prévia e a lista ficam ligadas. Serve para descobrir de onde vem um negrito, um alinhamento ou um espaço errado.

- **Clique numa linha da prévia**: a linha fica marcada em azul e a lista rola até os comandos que a geraram, todos selecionados. São os bytes desde o fim da linha anterior até o avanço que fechou esta (texto, `LF`, `ESC d` e o que estiver no meio), mais os comandos de formatação que ainda valem para ela, mesmo que tenham vindo lá em cima: o que ligou o negrito, a altura ou largura dupla, o sublinhado, o condensado, o itálico, a impressão invertida e o alinhamento centralizado ou à direita.
- **Clique num comando da lista**: a prévia marca e mostra todas as linhas que ele afeta. Um `ESC E 1` marca todas as linhas que saíram em negrito por causa dele; um texto marca as linhas onde ele foi impresso (mais de uma se quebrou); um código de barras ou QR code marca a imagem e o número embaixo. Com Ctrl ou Shift dá para escolher vários comandos de uma vez.
- Clicar fora do papel limpa a marcação. A marcação não sai no PNG nem no PDF.
- Funciona igual nas abas de arquivo e nas abas Rede.

### Comparar duas impressões

O botão **Comparar** abre uma janela com duas impressões lado a lado, rolando juntas, com o que mudou destacado. Serve para ver o que mudou num cupom depois de um ajuste no Lógica ou no ACBr.

- **Numa aba Rede**: clique com o botão direito numa impressão e escolha **Comparar com a anterior**. Para comparar duas quaisquer, selecione as duas com Ctrl + clique e escolha **Comparar as duas selecionadas** (ou clique em **Comparar** na barra).
- **Com arquivos**: clique em **Comparar** e escolha um arquivo para comparar com a impressão aberta, ou escolha dois arquivos de uma vez (Ctrl + clique) para comparar os dois. O arquivo gravado antes fica na esquerda.
- A mais antiga fica na esquerda. As linhas que mudaram ficam marcadas em vermelho na esquerda e em verde na direita. Onde um lado tem linhas que o outro não tem, o outro mostra um espaço listrado, para o resto continuar alinhado.
- Duas linhas contam como iguais quando saem iguais no papel: mesmo texto, negrito, tamanho, alinhamento e, nos códigos de barras e imagens, os mesmos pontos.
- **Próxima** e **Anterior** (F8 e Shift+F8) pulam de uma diferença para outra. O zoom funciona como na janela principal (Ctrl + roda do mouse). Esc fecha.
- Cada lado usa o modelo e as colunas da sua aba, ou os lembrados para o arquivo. Se os dois lados estiverem diferentes nisso, a janela avisa.

### Salvar a prévia

O ícone de disquete salva a impressão da aba aberta. No campo **Tipo** do Windows escolha o formato; o programa lembra o último usado.

- **PNG**: a imagem da prévia como aparece na tela, no zoom atual.
- **PDF**: o cupom com a mesma aparência da prévia (negrito, tamanhos, códigos de barras, QR code e imagens), no papel branco, com uns 76 mm de largura para 48 colunas. Cada cupom vira uma página da altura dele: a página quebra depois de cada corte, então uma aba Rede com várias impressões gera uma página por via. Um cupom muito comprido (mais de uns 75 cm) continua na página seguinte. O PDF guarda a imagem do cupom, então o texto não dá para selecionar nem pesquisar; para isso use o texto.
- **Texto** (`.txt`): as linhas como saem no papel, em UTF-8, com o alinhamento feito com espaços. Negrito, sublinhado e tamanhos não aparecem. Códigos de barras, QR codes e imagens viram uma marcação no lugar, com o conteúdo: `[código de barras EAN-13: 7891234567895]`, `[QR code: https://...]`, `[imagem 384 x 120 pontos]`. O corte aparece como `----- corte total -----`.

### Tema escuro

O botão **Tema escuro**, no canto direito da barra de baixo (ao lado do zoom), liga e desliga o tema escuro na hora, em todas as janelas abertas, inclusive a de comparação. A escolha fica guardada para a próxima vez que o programa abrir.

A prévia continua em papel branco no tema escuro, para ficar igual ao que sai na impressora. Os destaques em cima do papel (comparação e ligação comando-linha) usam as mesmas cores do tema claro. O PNG, o PDF e o texto salvos saem iguais nos dois temas. As janelas do próprio Windows (abrir, salvar e mensagens) seguem o tema do Windows. A barra de título, as barras de rolagem e o cabeçalho das listas só ficam escuros no Windows 10 de 2019 em diante.

### Logotipo da memória da impressora

Quando o Lógica manda imprimir o logotipo que fica gravado na impressora, a prévia mostra um aviso no lugar, porque a imagem está só na impressora. Dá para escolher uma imagem para aparecer ali, como sairia no papel.

- Clique com o botão direito no aviso do logotipo na prévia e escolha **Escolher uma imagem para o logotipo...**. Vale PNG, BMP, JPG ou GIF. A prévia de todas as abas abertas é refeita na hora.
- Cada logotipo tem a sua imagem: o `FS p 1` é o *logotipo 1*, o `FS p 2` é o *logotipo 2*, e o comando novo do ACBr (`GS ( L` ou `GS 8 L`, função 69) é identificado pelos dois códigos, por exemplo *logotipo 32/32*. Assim uma impressora com dois logotipos mostra cada um certo.
- A imagem sai em preto e branco, como na térmica: o transparente fica branco e cada ponto fica preto quando é mais escuro que o cinza do meio; cinzas claros somem. Cada pixel da imagem vira um ponto da impressora, então uma imagem de 384 pixels de largura ocupa 384 dos 576 pontos de um papel de 80 mm (48 colunas). Se ela passar da largura do papel (contando a largura dupla do comando), é reduzida para caber numa passada só, a partir da imagem original e antes de virar preto e branco, para letras pequenas continuarem legíveis.
- Respeita o alinhamento (`ESC a`) e a largura e altura dupla do comando (`FS p 1 1`, `FS p 1 2`, `FS p 1 3` e a escala do `GS ( L`).
- Para trocar ou tirar a imagem, clique de novo com o botão direito em cima dela. Sem imagem, volta o aviso.
- A escolha fica no `config.ini` (`logo.fs1=C:\caminho\logo.png`) e vale para todas as abas e para a linha de comando. O programa guarda só o caminho: se a imagem for apagada ou mudar de pasta, a prévia avisa *imagem não encontrada*; se ela for editada, a prévia usa a versão nova na próxima vez que desenhar.
- No texto salvo, a imagem aparece como `[logotipo 1 da memória]`.

## Impressora de rede

O botão **Rede** abre uma aba que funciona como uma impressora térmica de rede, sem precisar de arquivo. Cada clique abre mais uma aba, e cada aba recebe numa porta própria. Assim dá para ter uma aba para cada impressora do Lógica e ver cada via no lugar certo.

1. Clique em **Rede** para abrir a aba. Dê um **Nome** a ela (por exemplo COZINHA), confira a **Porta** e clique em **Ligar**. A primeira aba sugere a porta 9100, a segunda 9101, e assim por diante.
2. Coloque na porta da impressora o texto que aparece na faixa da aba, por exemplo `TCP:127.0.0.1:9100`. O botão **Copiar** da aba copia esse texto.
3. Cada impressão aparece na lista da esquerda da sua aba, com a mais nova em cima e já selecionada. Clique numa anterior para rever. Uma bolinha verde marca a aba que recebeu impressão nova.

Exemplo com as quatro impressoras do Lógica:

| Aba | Porta no visualizador | Porta da impressora no Lógica |
| --- | --- | --- |
| CAIXA | 9100 | `TCP:127.0.0.1:9100` |
| BAR | 9101 | `TCP:127.0.0.1:9101` |
| COZINHA | 9102 | `TCP:127.0.0.1:9102` |
| PETISCO | 9103 | `TCP:127.0.0.1:9103` |

- **Modelo** e **Colunas** valem para cada aba separadamente, então a COZINHA pode ser Bematech de 48 colunas e o CAIXA Epson de 32.
- Duas abas não podem ficar ligadas na mesma porta. Se tentar, a aba avisa qual outra aba já está usando a porta.
- Uma impressão termina quando a conexão fecha ou quando ela fica 0,7 s sem receber dados. Assim, cada impressão fica separada mesmo se o ACBr deixar a porta aberta.
- Os pedidos de status da Epson, da Bematech e da Daruma recebem a resposta "impressora pronta". Veja [Pedidos de status](#pedidos-de-status).
- **Aceitar de outros computadores** recebe impressões vindas de outra máquina da rede. O Windows pode pedir liberação no firewall.
- Clique com o botão direito numa impressão para salvá-la como `.prn` ou apagá-la, ou para limpar o histórico. A tecla Delete também apaga.
- Para achar uma impressão antiga, digite um texto dela no campo em cima da lista. Veja [Buscar no histórico](#buscar-no-histórico).
- O programa lembra as abas de rede abertas ao ser fechado, na mesma ordem: cada uma volta com o nome, a porta, o modelo, as colunas e a opção de aceitar outros computadores, ligada se estava ligada. Isso fica guardado em `%APPDATA%\VisualizadorEscPos\config.ini`.
- Fechar uma aba desliga aquela impressora e esquece a configuração e o histórico dela.
- Quem usava a versão com uma aba só não perde a porta: ela passa a ser a da primeira aba.

### Pedidos de status

Programas como o ACBr perguntam o estado da impressora antes ou depois de imprimir e ficam esperando a resposta. Cada aba Rede responde como uma impressora pronta: on-line, com papel, tampa fechada, gaveta fechada e sem erro. Uma conexão que só fez perguntas de status não aparece na lista de impressões.

| Pedido | Bytes | Resposta |
| --- | --- | --- |
| Epson `DLE EOT n` (n de 1 a 4) | `10 04 n` | `12` |
| Epson `GS r n` e `GS I n` | `1D 72 n`, `1D 49 n` | papel e gaveta ok, identificação de uma TM-T20 |
| Bematech status estendido | `1D F8 31` | 5 bytes: `90 91 90 91 10` |
| Bematech conjunto de comandos | `1D F9 43 00` | `00` (ESC/Bema) |
| Bematech identificação | `1D F9 27 n` | produto `MP-4200 TH`, número de série, data, firmware, interface Ethernet |
| Bematech `ENQ` | `05` | `29`, só em aba com modelo Bematech |
| Daruma `ENQ` | `05` | `10`, só em aba com modelo Daruma |
| Daruma `GS ENQ` | `1D 05` | `10` |
| Daruma firmware, modelo e configuração | `1B C7`, `1B C3`, `1B E5` | texto terminado em CR (`1.00`, `DR800`, configuração de 48 colunas com guilhotina) |

- O `ENQ` sozinho quer dizer coisas diferentes na Bematech e na Daruma, por isso a resposta segue o **Modelo** da aba. Com Epson e compatíveis ou Elgin, o `ENQ` fica sem resposta, mas também não vira impressão na lista. A cada `ENQ` recebido, a barra de status diz se a aba respondeu e com qual modelo, por exemplo *CAIXA: ENQ de 127.0.0.1 respondido como Bematech: 29*.
- Os pedidos de 1 e 2 bytes (`ENQ`, `GS ENQ`, `ESC 0xC7`...) só são respondidos quando chegam sozinhos, sem impressão junto, porque esses bytes aparecem soltos no meio de imagens. É assim que o ACBr manda.
- Na lista de **Comandos**, esses pedidos aparecem com o nome e o que perguntam, por exemplo `GS 0xF8 1  pedido de status estendido`, em vez de comando não reconhecido.

### Histórico em disco

As impressões recebidas pela rede não somem mais ao fechar o programa. Ao reabrir, cada aba volta com a sua lista, a mais nova em cima e já selecionada, e a numeração continua de onde parou.

- Cada impressão fica em `%APPDATA%\VisualizadorEscPos\historico\redeN`, uma pasta por aba (`rede1`, `rede2`...). São dois arquivos por impressão: os bytes crus, num `.prn` que abre direto no visualizador, e um `.ini` com a hora, a origem e o estado do repasse.
- A gravação roda em segundo plano, então não atrasa a tela nem o recebimento. Ao fechar, o programa espera até 3 s para terminar de gravar o que estiver na fila.
- **Apagar** e **Limpar histórico** também apagam do disco.
- Um repasse que ainda estava em andamento quando o programa fechou volta como *interrompida*.
- Clique com o botão direito na lista e abra **Histórico em disco** para escolher, para todas as abas Rede:
  - **Guardar as impressões no disco**: ligado por padrão. Desligar apaga o que já estava guardado no disco (a lista de agora continua até fechar). Ligar de novo grava a lista atual.
  - **Manter as últimas 100, 300 ou 1000** impressões por aba (300 por padrão). Vale também para a lista na tela.
  - **Apagar depois de 7, 30 ou 90 dias**, ou **Não apagar pelo tempo** (30 dias por padrão).
  - **Abrir a pasta do histórico** da aba no Explorer.
- As escolhas ficam no `config.ini` (`historico.guardar`, `historico.maximo` e `historico.dias`). Editando à mão dá para pôr outro número, de 1 a 10000 impressões e de 0 (sem limite) a 3650 dias.

### Buscar no histórico

O campo **Buscar nas impressões**, em cima da lista de cada aba Rede, mostra só as impressões que têm um texto, por exemplo o número do pedido, o nome do cliente ou um produto. **Ctrl+F** leva direto ao campo.

- A lista filtra enquanto você digita. Ao lado do campo aparece quantas impressões têm o texto, por exemplo *3 de 120*, ou *nenhuma* em vermelho.
- Na prévia, as linhas que têm o texto ficam marcadas em amarelo, e a prévia rola até a primeira.
- A busca é no texto como sai no papel, com a página de código, o modelo e as colunas da aba. Também acha o conteúdo de QR codes e o número de códigos de barras.
- Não diferencia maiúsculas, minúsculas nem acentos: `joao` acha `JOÃO`. Vários espaços contam como um, e um texto quebrado entre duas linhas também é achado.
- **Enter** (ou seta para baixo) vai para a lista. **Esc** limpa a busca e a lista volta inteira.
- Com a busca ativa, uma impressão nova que não tem o texto não entra na lista, mas a barra de status avisa que ela chegou. Clicar no aviso do Windows de uma impressão escondida limpa a busca para mostrá-la.
- **Comparar com a anterior** continua comparando com a impressão recebida logo antes, mesmo que ela esteja escondida pela busca. Selecionando duas da lista filtrada com Ctrl + clique, compara as duas.
- A busca vale para a aba e não fica guardada ao fechar o programa.

### Gaveta e bipe

A coluna **Sinais** da lista de cada aba Rede mostra *gaveta*, *bipe* ou *gaveta, bipe* quando a impressão manda abrir a gaveta ou bipar. A barra de status também diz *abre a gaveta*, *bipa* ou *abre a gaveta e bipa*, tanto ao receber quanto ao selecionar a impressão, e ao abrir um arquivo `.prn`. Na prévia o comando continua aparecendo como aviso no lugar onde ele está.

- Impressões carregadas do histórico em disco também ganham a marca. A coluna é preenchida aos poucos logo depois de abrir, para a lista aparecer na hora.
- A marca segue o modelo da aba, porque o comando muda de um modelo para outro (o `ESC v` abre a gaveta na Bematech e na Elgin, mas não na Epson). Trocando o modelo, a coluna é refeita.
- Parar o mouse em cima da linha também mostra o que a impressão faz.
- Comandos reconhecidos:

| Modelo | Gaveta | Bipe |
| --- | --- | --- |
| Epson e compatíveis | `ESC p m t1 t2` (m = 1 ou 49 é a gaveta 2), `DLE DC4 1 m t` | `ESC B n t`, `ESC ( A`, `DLE DC4 3`, `BEL` |
| Bematech e Elgin | `ESC v`, `ESC 0x80` (gaveta 2), `ESC p`, `DLE DC4 1` | `ESC ( A`, `ESC B`, `BEL` |
| Daruma | `ESC p` | `BEL` |

### Vias separadas pelo corte

Quando uma impressão traz várias vias com corte entre elas (por exemplo a via do cliente e a do estabelecimento), cada via aparece como um item próprio na lista da aba Rede: *12.1*, *12.2*, *12.3*. As vias ficam juntas, na ordem em que saíram, e a primeira é selecionada quando a impressão chega.

- Conta como corte o que a prévia mostra como corte, conforme o modelo da aba: `GS V`, `ESC i` e `ESC m` em todos, e também `ESC w` na Bematech e na Elgin (na Daruma o `ESC w` é altura dupla). Trocando o modelo, a lista é refeita.
- Um trecho sem nada para ver no papel não vira via: um corte no fim da impressão, só avanço de papel, gaveta ou bipe depois do último corte, ou dois cortes seguidos ficam junto da via anterior. Uma impressão com uma via só continua com um item só, como antes.
- Cada via é mostrada com a página de código, o alinhamento e o estilo que a impressora teria naquele ponto, mesmo quando esses comandos vêm só no começo da primeira via. A lista de comandos mostra só os da via, com a posição no arquivo inteiro.
- A coluna **Bytes** e a barra de status mostram o tamanho da via; parar o mouse na linha mostra *Via 2 de 3 da impressão #12* e o total da impressão. A coluna **Sinais** marca a gaveta e o bipe da via onde o comando está.
- **Buscar** acha a via que tem o texto. **Comparar com a anterior** numa via compara com a via anterior da mesma impressão (a primeira via compara com a última via da impressão anterior), e dá para comparar duas vias quaisquer com Ctrl + clique.
- O histórico em disco continua guardando a impressão inteira, como chegou, então as impressões guardadas antes também aparecem separadas. **Repassar de novo** e **Salvar como .prn** usam sempre a impressão inteira, com os bytes originais, e **Apagar** uma via apaga a impressão com todas as vias (o menu avisa).
- Para ver cada impressão inteira, com todas as vias num item só, desmarque **Separar as vias pelo corte** no botão direito da lista. A escolha vale para a aba e fica no `config.ini` (`redeN.separarVias`, ligado por padrão).

### Repassar para a impressora de verdade

Na faixa de cada aba Rede, **Repassar para** manda cada impressão recebida também para uma impressora física. A prévia aparece na tela como sempre e os mesmos bytes vão para a impressora, então dá para conferir a tela e o papel juntos.

- **Não repassar** (padrão): só mostra na tela.
- **Uma impressora do Windows**: a lista traz as impressoras instaladas e é atualizada ao abrir. Os bytes vão crus (RAW) pelo spooler, como o ACBr faz com uma impressora instalada.
- **Impressora de rede (IP:porta)**: digite o endereço ao lado, por exemplo `192.168.0.50:9100`. Sem porta, usa a 9100.
- A coluna **Repasse** da lista mostra *enviando...*, *enviada*, *falhou* ou *não enviada*. Quando falha, a linha fica vermelha e o motivo aparece ao parar o mouse em cima, na barra de status e na faixa da aba.
- O envio não trava a tela, e as impressões de uma aba saem na ordem em que chegaram.
- Clique com o botão direito numa impressão e escolha **Repassar de novo** para mandar outra vez.
- A aba não deixa repassar para a própria porta, nem para outra aba que acabe voltando para ela, porque a impressão ficaria rodando sem parar. Uma impressora do Windows cuja porta aponte para o próprio visualizador não tem como ser detectada; não use essa combinação.
- O destino de cada aba fica guardado no `config.ini` e volta igual ao reabrir. Se a impressora escolhida não estiver mais instalada, ela aparece como *(não encontrada)*.

### Aviso de impressão nova

Quando uma aba Rede recebe impressão com o visualizador minimizado ou atrás de outro programa, o Windows avisa. Com a janela na frente não há aviso, só a bolinha verde na aba.

- Aparece um aviso no canto da tela com o nome da aba que recebeu, o número da impressão, a origem e a hora. Se chegarem várias antes de você voltar, o aviso diz quantas são e qual foi a última.
- Clique no aviso (ou no ícone do visualizador que aparece ao lado do relógio) para trazer a janela de volta, como estava antes de minimizar, já na aba e na impressão avisada.
- O botão do visualizador na barra de tarefas pisca até você voltar para ele.
- O sino na barra de ferramentas liga e desliga cada parte: **Mostrar aviso do Windows**, **Piscar na barra de tarefas** e **Tocar um bipe** (o som de exclamação do Windows, desligado por padrão). As escolhas ficam no `config.ini`.
- Se o aviso não aparecer, confira se as notificações do Windows estão liberadas e se o *Assistente de foco* (*Não incomodar* no Windows 11) está desligado.

## Linha de comando

```
VisualizadorEscPos.exe arquivo.prn /png saida.png [colunas] [epson|bematech|elgin|daruma]
VisualizadorEscPos.exe arquivo.prn /pdf saida.pdf [colunas] [epson|bematech|elgin|daruma]
VisualizadorEscPos.exe arquivo.prn /txt saida.txt [colunas] [epson|bematech|elgin|daruma]
```

Pelo PowerShell ou cmd. No Git Bash o `/png` é convertido em caminho; use `//png`, `//pdf` ou `//txt`. O programa termina com código 0 quando gravou o arquivo e 1 quando não conseguiu. Sem colunas e modelo na linha de comando, usa os que o programa lembra para aquele arquivo (ou 48 e Epson).

## O que é simulado

Negrito, altura e largura dupla, sublinhado, itálico, condensado, impressão invertida, fonte B, alinhamento, páginas de código (437, 850, 860, 863, 865, 858, 866, 1252), avanço de linhas e corte.

Desenhados de verdade, legíveis por leitor de código de barras:

- **Códigos de barras**: CODE128, EAN-13, EAN-8, UPC-A, UPC-E, ITF, CODE39, CODE93 e CODABAR, com o número embaixo ou em cima conforme `GS H`, e a largura e altura de `GS w` e `GS h`.
  - **CODE39**: o `*` de início e fim é colocado pelo programa quando não vem nos dados, e aparece no texto do código, como na impressora.
  - **CODE93**: aceita qualquer caractere de 0 a 127 (minúsculas e controles usam os caracteres de troca) e calcula os dois dígitos verificadores.
  - **CODABAR**: os dados devem começar e terminar com A, B, C ou D (minúsculas também valem); sem nenhum dos dois, usa A nas duas pontas.
  - **UPC-E**: aceita 6, 7 ou 8 dígitos (com o sistema numérico 0 ou 1 e o verificador), ou os 11 ou 12 dígitos do UPC-A quando ele pode ser comprimido. Sem o verificador, ele é calculado.
  - Dados que a impressora recusaria (um caractere fora da tabela, por exemplo) continuam aparecendo como aviso no lugar.
- **QR code**: nos comandos da Epson (`GS ( k`), da Bematech (`GS k Q`), da Elgin (`GS k 11`) e da Daruma (`ESC 0x81`), respeitando o tamanho do módulo e o nível de correção.
- **Imagens**: raster (`GS v 0`) e em colunas (`ESC *`), como o logotipo enviado pelo ACBr.

O logotipo gravado na memória da impressora aparece como um aviso, ou como a imagem escolhida para ele (veja [Logotipo da memória da impressora](#logotipo-da-memória-da-impressora)). O bipe e a gaveta aparecem como um aviso no lugar e ficam marcados na lista da aba Rede (veja [Gaveta e bipe](#gaveta-e-bipe)). Os comandos de cada modelo seguem os do ACBr (`ACBrEscPosEpson`, `ACBrEscBematech`, `ACBrEscElgin`, `ACBrEscDaruma`).

## Compilar

Rode `build.bat`. Usa o `csc.exe` do .NET Framework 4, que já vem no Windows; o executável sai em `bin\`.
