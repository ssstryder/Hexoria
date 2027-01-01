# Hexoria | Cria a landing page do jogo

Assume a direção de arte, a escrita e o desenvolvimento frontend da página oficial de **Hexoria**. Cria uma landing page completa, responsiva e funcional em português de Portugal. Entrega a página implementada, com a interação descrita abaixo, os ficheiros necessários e uma forma simples de a abrir localmente.

## A ideia que deve ficar na memória

**Todos veem a ilha. Só tu vês a tua mão.**

Imagina uma noite de jogos. O Bruno olha para o ecrã da sala, vê que tens oito pontos e aceita trocar contigo. Há uma carta no teu telemóvel que ele desconhece. Já tens nove pontos. Só te falta argila para ganhar.

Faz o visitante viver este momento. A primeira imagem apresenta a ilha que todos partilham. A seguir, a página aproxima-se das cartas que só o jogador vê. Uma troca e uma construção revelam por que razão a diferença entre os dois ecrãs muda a partida.

Escreve para a pessoa que costuma juntar os amigos para jogar. Nos primeiros cinco segundos, ela deve reconhecer um jogo de tabuleiro em 3D, perceber que dá para 2 a 6 pessoas e descobrir que pode usar o telemóvel à volta do mesmo ecrã. O objetivo da página é levá-la a experimentar uma jogada, ver o jogo em movimento e querer reunir o grupo.

## Antes de desenhar

Inspeciona as imagens, as cartas e o vídeo disponíveis. Se tiveres acesso ao projeto, consulta `README.md`, `Docs/STATUS.md`, `Hexoria/Assets/Scripts/Data/Lang.cs` e `Hexoria/Assets/ScriptableObjects/GameModes/MATCH_Standard.asset`. Em caso de divergência, usa as regras e traduções atuais do jogo. A apresentação em `Tools/page/page.html` tem material visual útil, mas a informação sobre idiomas e jogo pela internet está desatualizada.

Se recebeste apenas este prompt e o kit de ficheiros, tens aqui os factos e a direção de que precisas. Usa os caminhos relativos à raiz do kit. Se estiveres sem imagens, cria uma composição original e simples em SVG com hexágonos, estradas, casas e cartas. Identifica-a como ilustração. Mantém a jogada funcional e omite o vídeo e as respetivas ligações se o ficheiro estiver ausente.

## Direção de arte

Pensa numa caixa de jogo de tabuleiro aberta sobre uma mesa. A ilha parece uma miniatura que apetece explorar de perto. As cartas têm ilustrações, cantos gastos pela luz e uma pequena espessura. O mar azul-petróleo liga as secções. O trigo, a argila, as florestas e as peças dos jogadores trazem a cor.

| Elemento | Escolha |
| --- | --- |
| Mar profundo | `#113648` para a abertura e o fecho |
| Mar junto à costa | `#2F8D98` para ligar a imagem ao fundo |
| Espuma | `#DCEBE6` para linhas e pequenos pormenores |
| Marfim | `#FBF3DF` para texto sobre o mar e a superfície da jogada |
| Tinta | `#16242C` para texto em fundo claro |
| Bronze | `#D29D5F` com texto escuro para a ação principal |

Usa **Young Serif** nos títulos e **Instrument Sans** no texto e nos controlos. Títulos expressivos, em maiúsculas e minúsculas naturais, com quebras pensadas. Corpo de 17 a 20 px, entrelinha de cerca de 1,5 e linhas curtas. Reserva o trabalho ornamental para as peças, as cartas e a costa. Usa sombras curtas com a mesma direção de luz dos modelos.

Trabalha com uma composição assimétrica e um ritmo simples. Abre com uma panorâmica, aproxima-te da mão e volta à ilha em movimento. Evita grelhas de caixas iguais, efeitos de vidro, néon, fundos de partículas, hexágonos decorativos repetidos e imagens genéricas de fantasia. Mantém o aspeto colorido e de formas geométricas simples do jogo.

## Percurso e texto da página

### 1. Abertura

Cabeçalho discreto com a marca **Hexoria** e ligações para «A jogada», «Como jogar» e «Vídeo». Em ecrãs estreitos, reduz a navegação ao essencial. Evita uma barra que tape a ilha.

Usa este texto como versão principal.

> **Todos veem a ilha. Só tu vês a tua mão.**
>
> Hexoria é um jogo de tabuleiro em 3D para 2 a 6 pessoas. À volta do mesmo ecrã, cada um joga no seu telemóvel. Online, cada um joga no seu computador.
>
> **Experimentar uma jogada**　 Ver partida em 70 segundos

O primeiro botão leva a `#jogada`. O segundo leva ao leitor em `#video`. O nome Hexoria deve ter presença suficiente para se reconhecer a marca mesmo numa captura do primeiro ecrã.

Em computador, dá cerca de 40% da largura ao texto, alinhado à esquerda, e o restante à ilha. Usa `island.jpg` em grande escala. Prolonga o mar nas margens com uma transição suave, sem moldura visível. Deixa ler os números, ver os portos e distinguir as ovelhas. No limite inferior, faz espreitar duas cartas de verso e uma carta de Monumento, como se estivessem na mão de quem visita a página. Mantém texto e botões fora dos terrenos.

Em telemóvel, compõe de novo a cena. Mostra a marca, o título, a ilha e a ação principal cedo. Faz o texto correr sobre mar livre, mantém a ilha reconhecível e reduz a sobreposição das cartas. Evita encolher o layout de computador ou prender a abertura a uma altura fixa.

### 2. A jogada que explica o jogo

**«A mesa vê 8 pontos. Tu tens 9.»**

> É o teu turno. O teu Monumento vale um ponto em segredo. Com mais uma povoação, ganhas. O Bruno tem a argila que te falta. O que lhe dás em troca?

Cria uma **demonstração interativa** curta, identificada como «Jogada de exemplo». Usa as cartas reais, uma pequena porção de tabuleiro com uma estrada azul e um vértice livre válido. Mostra «Na mesa · 8» e «Na tua mão · +1» junto aos elementos correspondentes. A pontuação total privada é 9. A cena começa depois do lançamento dos dados. Já existe uma estrada tua até ao local de construção e tens uma peça disponível.

| Momento | Comportamento |
| --- | --- |
| Mão inicial | Mostra 1 madeira, 1 trigo e 2 lãs. Mantém o Monumento separado dos recursos. Mostra o custo da povoação com ícones e nomes. Precisas de 1 madeira, 1 argila, 1 trigo e 1 lã. |
| Escolha | Dá duas opções explícitas, «Dar 1 lã» e «Dar 1 trigo». Em ambos os casos, o Bruno aceita dar 1 argila nesta simulação. |
| Se der trigo | Atualiza a mão para 1 madeira, 1 argila e 2 lãs. Explica «Já tens argila, mas agora falta-te o trigo para construir.» Oferece «Tentar outra troca» para repor o exemplo. |
| Se der lã | Mostra a lã a sair e a argila a entrar. Resta exatamente uma carta de cada recurso necessário. Destaca o vértice e ativa «Construir povoação». |
| Construção | Consome os quatro recursos e coloca a povoação. Os 8 pontos públicos passam a 9. Revela o ponto do Monumento e mostra 10 a todos. Escreve «Ganhaste. O Bruno só agora viu o décimo ponto.» |
| Repetição | Oferece «Repetir jogada» e uma ligação para o vídeo. Reinicia todo o estado, incluindo cartas, pontuação, peça e mensagens. |

O Monumento já conta desde o início. Nunca peças ao visitante que o jogue nem somes o ponto duas vezes. A troca é um acordo neste exemplo. Numa partida, o outro jogador pode recusar ou fazer uma contraproposta. O reinício pertence à demonstração da página.

Faz a interação caber num ecrã de telemóvel tanto quanto possível. Usa botões acessíveis por toque e teclado. Um toque deve bastar para escolher, sem arrastar cartas. Anuncia as mudanças de mão e de pontuação com texto visível e uma região `aria-live="polite"`. Sem JavaScript, apresenta a jogada resolvida numa sequência curta e legível.

### 3. Como jogar com os amigos

**«Onde é que se joga hoje?»**

Mostra uma captura vertical do telemóvel junto à explicação do modo local. Escolhe `phone2.png` para se ver o leque de cartas. Mantém a captura separada da simulação anterior, pois mostra outra partida. Dá às duas formas de jogar títulos e textos fáceis de comparar.

**Na mesma sala**

> Abre «Local, com telemóveis» no computador. Liga os telemóveis à mesma rede Wi-Fi e lê o código QR que aparece no ecrã. Cada pessoa escolhe um nome e joga no navegador do seu telemóvel. Só tu vês as tuas cartas.

**Cada um no seu computador**

> Em «Multijogador», cria uma sala online e partilha o código com os amigos. Também podem jogar em rede local. Todos precisam de uma versão compatível do jogo.

Não mostres um QR de uma sessão de teste. Deixa claro que o jogo corre no computador e que o telemóvel dispensa instalação no modo local.

### 4. A partida em movimento

**«Uma partida em 70 segundos»**

> Repara onde nascem as primeiras povoações. Quando saem os dados, até quem está à espera da sua vez pode receber recursos.

Apresenta o vídeo real em 16:9 com `poster.jpg`, controlos nativos, reprodução no próprio ecrã e som apenas por iniciativa do visitante. Reserva o espaço antes de carregar. Se a reprodução falhar, permite abrir o ficheiro de vídeo diretamente. Não descarregues o vídeo inteiro na abertura.

Junto ao vídeo, explica o essencial em três frases curtas.

> **Lança os dados.** As regiões com esse número dão um recurso por povoação vizinha e dois por cidade. Se lá estiver o ladrão, essa região não produz.
>
> **Faz uma proposta.** Troca com os outros jogadores ou com o banco. Nos portos consegues melhores condições.
>
> **Constrói.** Abre caminho com estradas, funda povoações e transforma-as em cidades. Ganha quem chegar primeiro aos 10 pontos no seu turno.

### 5. Dúvidas antes de reunir o grupo

Usa uma lista compacta de perguntas expansíveis. Mantém estas respostas curtas.

- **Dá para jogar só a dois?** Sim. A ilha adapta-se ao número de jogadores, de 2 a 6. Ainda não há adversários controlados pelo computador.
- **É preciso instalar alguma coisa no telemóvel?** Não. Basta o navegador e uma ligação à mesma rede Wi-Fi do computador que corre o jogo.
- **Posso jogar em português?** Sim. O jogo abre em inglês. Em «Settings», escolhe «Language» e depois «Português (PT)». Cada telemóvel pode escolher o seu idioma.
- **Podemos continuar noutro dia?** No modo local com telemóveis, o computador guarda uma partida. Para continuar, escolhe a opção de retomar. Cada pessoa lê o novo código QR e usa o mesmo nome de antes.

### 6. Fecho

Volta ao mar profundo. Deixa a povoação azul construída junto à costa, com as cartas pousadas ao lado.

> **A quem pedias a última argila?**

Por defeito, usa «Experimentar uma jogada» ou «Repetir jogada» se a pessoa já concluiu a demonstração. Nesse caso, reinicia-a ao voltar. Se existir um endereço público confirmado para o instalador de Windows, dá prioridade a «Transferir para Windows» no fecho e no cabeçalho. Guarda esse endereço numa única configuração opcional. Na ausência dele, omite a opção de transferência por completo. Um instalador local não é um endereço público.

Termina com «Hexoria está em desenvolvimento.» Só inclui ligações oficiais fornecidas e funcionais. Evita preços, datas, avaliações, testemunhos, números de utilizadores ativos, promessas de lançamento, lojas ou plataformas sem confirmação. Não inventes formulários de registo, salas reais, chat ou uma versão integral jogável no navegador.

## Ficheiros visuais

Usa estes caminhos a partir da raiz do projeto ou do kit. Copia para a página apenas o que utilizares. Preserva as licenças das fontes.

| Caminho | Utilização |
| --- | --- |
| `Tools/page/pictures/island.jpg` | Panorâmica da ilha sem interface |
| `Tools/page/pictures/phone2.png` | Mão de cartas no telemóvel |
| `Tools/page/pictures/phone1.png` | Alternativa com a escolha de um local de construção |
| `Tools/page/pictures/poster.jpg` | Capa do vídeo |
| `Video/Hexoria_gameplay_leve_720p.mp4` | Partida real, cerca de 70 s, 1280 × 720 |
| `Hexoria/Assets/StreamingAssets/Phone/` | Cartas, terrenos, ícones e peças em WebP |
| `Hexoria/Assets/Art/Fonts/` | Young Serif e Instrument Sans, com os respetivos ficheiros OFL |

Para a mão usa `CARD_Timber.webp`, `CARD_Clay.webp`, `CARD_Grain.webp`, `CARD_Wool.webp` e `CARD_Landmark.webp`. Para os versos usa `CARD_Back.webp` e `CARD_BackDevelopment.webp`. Para o recorte de tabuleiro combina `HEX_grain.webp`, `HEX_wool.webp` e `HEX_clay.webp` com `PCE_Road_1.webp` e `PCE_Settlement_1.webp`. Usa os nomes em português em texto HTML, mesmo quando a ilustração original traz uma palavra em inglês. Mantém as proporções da arte.

## Implementação e entrega

- Se já houver uma aplicação web dedicada à landing page, segue as convenções desse projeto. Num projeto Unity ou numa pasta com o kit, cria uma pasta independente `Landing/` com HTML, CSS, JavaScript e ficheiros locais. Preserva o jogo, a interface dos telemóveis e a apresentação existente.
- Privilegia uma página estática leve. Não carregues Unity, um motor 3D ou uma biblioteca de animação para mostrar a ilha. Não incorpores o vídeo em base64. Dá prioridade à panorâmica e adia as imagens fora do primeiro ecrã.
- Faz o movimento responder à jogada. A carta desloca-se, a peça assenta e a pontuação muda. Usa transições curtas, sem bloquear a navegação. Respeita `prefers-reduced-motion` com mudanças imediatas.
- Usa `lang="pt-PT"`, um único H1, hierarquia semântica, descrições de imagem úteis, foco visível, contraste legível e alvos de toque de pelo menos 44 px. Nenhuma decisão pode depender só da cor ou de passar o rato.
- Usa o título «Hexoria | Jogo de tabuleiro em 3D para 2 a 6 pessoas». Escreve uma descrição curta para pesquisa e partilha. Usa uma imagem real da ilha na pré-visualização e configura URLs absolutas apenas quando conheceres o domínio.
- Verifica a página a 320, 390, 768, 1440 e 1920 px. Confirma que os botões permanecem legíveis, que as cartas não tapam o custo, que as âncoras funcionam e que não há deslocação horizontal.
- Percorre os dois caminhos da troca, o reinício, a vitória e a repetição. Testa o teclado, o vídeo, a ausência de endereço de transferência e os cliques rápidos. Corrige falhas antes da entrega.

Entrega a versão funcional, uma pré-visualização de computador e outra de telemóvel se o ambiente o permitir, instruções curtas para abrir a página e um resumo do que testaste. Distingue os testes realizados dos que ficaram por fazer. Mantém a publicação fora deste trabalho.
