# Identidade portuguesa do Hexoria

**Decisão de projeto** — Manter a experiência de jogo atual. Dar ao tabuleiro, às peças e à interface uma identidade portuguesa. Hexoria mantém-se como nome provisório. A [lista de nomes e a pesquisa preliminar](COMERCIALIZACAO.md#propostas-de-nome) ficam disponíveis para quando a escolha for retomada.

## O que se mantém

- Tabuleiro hexagonal, geração dos mapas, posições, probabilidades e equilíbrio.
- Mantêm-se os cinco recursos originais de madeira, trigo, lã, minério e argila (barro).
- Estradas, aldeias, cidades, portos, ladrão, cartas, trocas e condições de vitória.
- Turnos individuais, incluindo nas partidas de cinco e seis jogadores.
- Modos local, com telemóveis e online, gravações e reconexão.
- Estilo 3D low-poly, inglês por predefinição e português de Portugal à escolha.

## Direção artística proposta

Uma estrada de pedra sai do cais, passa entre casas caiadas e sobe até a um moinho. A ilha mantém as florestas, os campos de trigo, as pastagens, as montanhas e as pedreiras.

| Elemento atual | Inspiração visual | Como preservar a leitura do jogo |
|---|---|---|
| Aldeia | Casa caiada, telha de barro, faixa de cor e chaminé algarvia | Usar a cor do jogador no embasamento e nas portadas. |
| Cidade | Conjunto de casas, praça de calçada e torre sineira | Silhueta mais alta do que a aldeia e base da mesma cor. |
| Estrada | Calçada ondulada com lancis e bandeirola na cor do jogador | Manter a cor contínua do jogador e as extremidades bem visíveis. |
| Porto | Cais de madeira, barcos de pesca e velas de pano cru | Conservar os rácios e os ícones de troca desimpedidos. |
| Terreno sem produção | Dunas costeiras com vegetação rasteira | Evitar adereços que sugiram recursos disponíveis. |
| Ladrão | Salteador de capa escura e chapéu de aba larga | Não tapar o número nem as peças vizinhas. |

### Menus, cartas e som

- Usar frisos de azulejo azul e branco nas margens dos menus, com pequenos apontamentos de ocre. Reservar as zonas de texto para fundos lisos.
- Experimentar padrões de calçada em separadores e uma rosa dos ventos no ecrã de carregamento. Conservar os símbolos e as cores funcionais das cartas.
- Manter o [emblema marítimo](images/emblema-porto.png) como estudo sem nome definitivo.
- Experimentar música original com guitarra portuguesa e cordas, acompanhada por ambiente discreto de mar, cais e aldeia. Os alertas de turno têm de se ouvir claramente.

### Primeira amostra 3D

![Aldeia, cidade e porto com o barco animado](../Blender/previews/portugal.png)

A primeira versão inclui uma casa caiada com chaminé algarvia, uma praça com torre sineira e um cais com lota e farolim. Os telhados mantêm a cor da telha. A base, as portadas, os frisos e a cúpula identificam o jogador. O barco conserva o movimento original. A imagem acima mostra os modelos ampliados a escalas diferentes para facilitar a comparação.

Os modelos e os ícones das seis cores são gerados no Blender. Ver [instruções de exportação](ASSET_PIPELINE.md#portuguese-buildings).

### Terrenos portugueses

![Seis terrenos sem as fichas numeradas](../Blender/previews/terrenos-pt.png)

| Terreno | Produção original | Referências visuais |
|---|---|---|
| Floresta | Madeira | Pinhal litoral com pinheiros-mansos e pilhas de troncos |
| Campos de cultivo | Trigo | Searas alentejanas, papoilas e moinho caiado com faixa azul |
| Pastagem | Lã | Rebanhos entre muros de pedra seca das Beiras |
| Montanha | Minério | Mariolas, sinal de trilho e filões na serra da Estrela |
| Pedreira | Argila | Forno e talhas de São Pedro do Corval |
| Deserto | Sem produção | Dunas, vegetação rasteira e arco rochoso do Algarve |

Cada terreno produtivo tem duas variantes. As descrições do painel estão em inglês e português de Portugal. As seis imagens para telemóvel usam os mesmos modelos. Os identificadores, os percursos animados e os custos das construções mantêm-se.

### Estradas e ladrão

![Três cores de estrada e o ladrão em detalhe](../Blender/previews/estradas-ladrao.png)

A faixa central das estradas usa ondas de pedra clara e escura inspiradas no Rossio. Os lancis, as extremidades e a bandeirola mostram a cor do jogador. O salteador usa uma capa de pregas, um lenço encarnado e um chapéu de aba larga. Leva um bordão e uma bolsa. A base circular conserva o tamanho original.

As cartas Patrulha e Estradas, o ícone de construção e as imagens do tabuleiro no telemóvel usam os novos modelos. Ver [exportação](ASSET_PIPELINE.md#roads-and-raider).

### Validação

Os quatro FBX passaram a verificação de materiais e de orçamento de triângulos. O teste automático no Unity a 1366 × 768 capturou a preparação e a vitória com quatro jogadores e o tabuleiro com seis. As doze imagens das peças para telemóvel têm margem transparente. Falta a avaliação com pessoas, televisão e telemóveis reais.

1. Usar a mesma semente e câmara para comparar uma aldeia, uma cidade e um porto antes e depois.
2. Verificar a leitura em seis cores, com a câmara afastada e numa televisão vista do sofá. Rever também as cartas no telemóvel.
3. Pedir aos jogadores que identifiquem a inspiração do cenário, os donos das peças e o custo de uma troca sem lhes dar pistas.
4. Confirmar que a mesma gravação abre com os mesmos lugares, recursos, cartas e turno. Só depois alargar o tratamento visual ao resto do tabuleiro.

## Arquivo de ideias para o futuro

Sugestões guardadas para discussão futura. Nenhuma está aprovada para implementação nesta fase.

- **Cenário histórico** — Portugal dos séculos XV e XVI, com liberdade artística. Alternativa entre um mapa geográfico e ilhas geradas a cada partida.
- **Regiões** — Minho agrícola, Trás-os-Montes mineiro, vinhas do Douro, pastagens das Beiras, salinas de Aveiro, comércio de Lisboa, cereais e olivais do Alentejo, pesca algarvia, açúcar e vinho da Madeira e rotas dos Açores.
- **Cadeias de produção** — Uvas em vinho na adega, azeitonas em azeite no lagar, peixe e sal em peixe salgado, trigo em farinha no moinho, lã em tecido na tecelagem e madeira e tecido em caravelas no estaleiro.
- **Edifícios especializados** — Vila intermédia, castelo, mosteiro, mercado, estaleiro, farol e universidade. Monumentos únicos inspirados na Torre de Belém, Mosteiro dos Jerónimos, Universidade de Coimbra, Castelo de Guimarães, Convento de Cristo e Palácio Nacional de Sintra.
- **Contratos entre portos** — Um jogador fornece vinho do Douro, outro disponibiliza o porto de Lisboa e um terceiro transporta a carga. Negociam o prazo e a divisão dos ganhos. Uma versão mais simples usaria dois jogadores e uma entrega conjunta.
- **Navegação** — Caravelas e naus, rotas terrestres e marítimas, preços variáveis, ventos, tempestades, piratas, expedições e descoberta de ilhas.
- **Prestígio** — Explorar vitórias por riqueza e contratos, navegação, desenvolvimento urbano, cultura ou produção industrial.
- **Expansões possíveis** — Ilhas Atlânticas, Era da Vela, Piratas e Corsários, Cortes Reais, Ibéria e Colheitas. Guardar os títulos internacionais para a fase de escolha da marca.
