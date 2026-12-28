# Hexoria: pedido de design das cartas

Este ficheiro é para o ChatGPT. Lê-o todo antes de gerares a primeira imagem.

## O que te peço

Desenha as ilustrações das cartas do **Hexoria**, um jogo de tabuleiro 3D digital para 2 a 6 jogadores. Numa ilha de hexágonos, os jogadores juntam recursos, trocam cartas, constroem estradas, povoações e cidades, e fogem dos salteadores.

São **11 imagens**: 5 recursos, 5 cartas de desenvolvimento e 1 verso. No fim há 5 símbolos pequenos.

**Como trabalhar**
1. Gera primeiro só a carta **Timber** e espera pela minha aprovação do estilo.
2. Depois gera as outras uma a uma, sempre no mesmo estilo da carta aprovada.
3. Faz uma imagem por ficheiro. Nunca juntes várias cartas na mesma imagem.

## O que o jogo já desenha (não incluas na imagem)

O jogo põe por cima da tua ilustração a moldura, os cantos redondos, o nome da carta, a descrição e os números. Por isso a imagem deve ser **só a ilustração, até às bordas**:

- sem texto, letras, números ou logótipos
- sem moldura e sem cantos redondos
- sem desenhar a carta como objeto (nada de carta pousada numa mesa, sem sombra à volta, sem mãos)

## Referência

Se eu juntar a imagem `cartas_atuais.png`, são as cartas que o jogo tem agora, feitas com os modelos 3D. Em cima: Timber, Clay, Grain, Wool, Ore e o verso. Em baixo: Patrol, Landmark, Road Crew, Windfall e Levy. Mantém os motivos, as cores e o hexágono, e melhora a qualidade da ilustração.

## Medidas

| | |
|---|---|
| Formato | vertical, 3:4 |
| Tamanho ideal | 1536 × 2048 px |
| Se só conseguires 1024 × 1536 | serve, eu recorto em cima e em baixo |
| Ficheiro | PNG, sem transparência |
| Zona segura | tudo o que é importante dentro do **quadrado central** (a toda a largura) |

A mesma imagem aparece em três tamanhos:

- **Na mão**, com cerca de 90 píxeis de largura, em leque. As outras cartas tapam quase metade da imagem.
- **Nas trocas**, com cerca de 70 píxeis de largura.
- **Ampliada**, recortada em quadrado: perde-se a parte de cima e a de baixo.

Por isso: um só motivo grande ao centro, silhueta clara e poucos pormenores pequenos. Tem de se reconhecer em 70 píxeis.

## Estilo

Jogo de mesa de fantasia, estilizado e com acabamento de luxo. Parece uma ilustração pintada à mão de uma maqueta low-poly: formas facetadas e simples, luz quente do lado esquerdo, sombras suaves, cores cheias mas não fluorescentes.

- O motivo está sobre um **hexágono claro**, com a ponta virada para cima. É a marca visual do Hexoria e aparece em todas as cartas.
- O fundo tem a cor da carta, mais clara em cima e mais escura em baixo, com linhas finas de hexágonos quase invisíveis.
- As cartas de recurso são simples: um objeto. As de desenvolvimento são uma pequena cena sobre uma base hexagonal de terreno.

**A evitar:** fotorrealismo, anime, brilhos e partículas em excesso, néon, dourados exagerados, fundos cheios, aspeto genérico de IA.

**Tem de ser original.** Não imites a arte, as molduras nem os símbolos de Catan, UNO ou de outro jogo existente.

### Cores comuns

| Uso | Cor |
|---|---|
| Creme do hexágono e da moldura | `#F8F0DE` |
| Azul-tinta das cartas de desenvolvimento | `#1C2833` |
| Bronze dos pormenores | `#C2915A` |

## Texto base

Junta este texto ao pedido de cada carta:

> Full-bleed illustration for a digital board game card, vertical 3:4. Premium stylized fantasy tabletop look, hand-painted low-poly diorama, clean faceted shapes, warm key light from the upper left, soft shadows, rich but natural colours. One large subject in the centre, clear silhouette, readable at 70 pixels wide. Behind the subject a pale pointy-top hexagon; the background is a single colour, lighter at the top and darker at the bottom, with very faint concentric hexagon lines. All important content inside the central square. No text, no letters, no numbers, no logo, no frame, no border, no rounded corners, no card mock-up.

## As 5 cartas de recurso

Moldura creme. Um só objeto, grande, sobre o hexágono creme.

| Ficheiro | Carta | Cor do fundo | Texto a juntar |
|---|---|---|---|
| `CARD_Timber.png` | Timber (madeira) | `#3D6E40` | Subject: a neat stack of six short pine logs with pale cut ends. Background deep forest green #3D6E40. |
| `CARD_Clay.png` | Clay (barro) | `#B85C38` | Subject: a small stack of fired terracotta bricks, slightly uneven edges. Background warm terracotta #B85C38. |
| `CARD_Grain.png` | Grain (cereal) | `#E0A333` | Subject: one upright sheaf of golden wheat tied with rope. Background harvest gold #E0A333. |
| `CARD_Wool.png` | Wool (lã) | `#85A85C` | Subject: a fluffy pile of white raw wool. Background soft meadow green #85A85C. |
| `CARD_Ore.png` | Ore (minério) | `#5C75A1` | Subject: a dark slate rock with blue ore crystals growing out of it. Background steel blue #5C75A1. |

As cinco têm de se distinguir pela cor **e** pela forma, para quem não vê bem as cores. Atenção à madeira e à lã: os dois verdes têm de ser bem diferentes.

## As 5 cartas de desenvolvimento

Moldura azul-tinta com fio de bronze. Uma pequena cena sobre uma base hexagonal de terreno. O hexágono atrás da cena é uma versão clara da cor do fundo.

| Ficheiro | Carta | O que faz no jogo | Cor do fundo | Texto a juntar |
|---|---|---|---|---|
| `CARD_Patrol.png` | Patrol | Move os salteadores e rouba um jogador | `#6B3D45` | Scene: a hooded raider in a dark cloak with a red mantle, holding a spear with a small red pennant, standing on a hexagonal slab of desert sand with a few rocks. Mysterious, not gory. Background dusky wine red #6B3D45. |
| `CARD_Landmark.png` | Landmark | Vale um ponto de vitória, em segredo | `#CC8F45` | Scene: a small proud walled town with one tall tower and red roofs on a hexagonal slab of grass, a few round trees. Background warm amber #CC8F45. |
| `CARD_RoadCrew.png` | Road Crew | Constrói duas estradas grátis | `#4A7880` | Scene: a road being built across a hexagonal slab of grass, a wooden cart full of clay, a pile of logs and a barrel beside it. No people. Background muted teal #4A7880. |
| `CARD_Windfall.png` | Windfall | Tira dois recursos à escolha do banco | `#598054` | Scene: a generous heap of goods on a hexagonal slab of grass: wheat sheaf, wool, logs, bricks and blue ore around two wooden crates. Background fresh green #598054. |
| `CARD_Levy.png` | Levy | Escolhe um recurso e todos te dão até dois | `#705C8C` | Scene: a heavily loaded tax cart with crates, barrels and a hay bale on a hexagonal slab of pale sand. Background royal muted purple #705C8C. |

## O verso

| Ficheiro | Texto a juntar |
|---|---|
| `CARD_Back.png` | Card back, no subject and no scene. Dark ink blue #1C2833 with concentric pointy-top hexagon outlines in bronze #C2915A, one stronger ring and a small solid bronze hexagon in the exact centre. Flat, elegant, perfectly symmetrical. Ignore the pale hexagon described above. |

O verso é igual para todas as cartas e tem de ficar igual quando se roda 180 graus.

## Os 5 símbolos pequenos

Só depois de as cartas estarem aprovadas. Aparecem nos custos, com **21 píxeis**, por isso têm de ser ainda mais simples.

- quadrados, 1024 × 1024 px, PNG com **fundo transparente**
- o mesmo objeto da carta, sem hexágono, sem fundo e sem sombra no chão
- o objeto ocupa cerca de 90% do quadrado

Ficheiros: `ICO_Timber.png`, `ICO_Clay.png`, `ICO_Grain.png`, `ICO_Wool.png`, `ICO_Ore.png`

## Antes de entregares cada imagem, confirma

- [ ] Não há texto, moldura nem cantos redondos
- [ ] O motivo está todo dentro do quadrado central
- [ ] Reconhece-se quando a imagem é reduzida a 70 píxeis de largura
- [ ] O estilo, a luz e o hexágono são iguais aos da carta Timber aprovada
- [ ] A cor do fundo é a da tabela
