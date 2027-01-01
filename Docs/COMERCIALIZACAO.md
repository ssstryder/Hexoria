# Preparação comercial do Hexoria

**Decisão atual** — Manter o jogo e dar-lhe uma [identidade portuguesa](IDENTIDADE_PORTUGUESA.md) através da apresentação. Hexoria continua a ser o nome provisório. A escolha da marca fica para mais tarde. As propostas de novas regras estão guardadas para referência.

**Objetivo da versão 1.0** — Jogo de estratégia e negociação para 1 a 6 pessoas, com adversários controlados pelo computador, partidas online e uma experiência de sala em que a televisão mostra o tabuleiro e cada pessoa usa o telemóvel para gerir a sua mão. Manter turnos individuais, mesmo com cinco ou seis jogadores. Inglês por predefinição e português de Portugal à escolha.

Partimos da versão 0.4.8. Consultar o [estado dos testes](STATUS.md), a [lista de melhorias](IDEIAS.md) e o [plano técnico](DEVELOPMENT_PLAN.md). Assinalar cada tarefa quando houver uma decisão registada, uma versão testada ou outra prova de conclusão.

| Prioridade | Momento | Decisão |
|---|---|---|
| P0 | Agora | Como tornar o jogo reconhecivelmente português sem mudar a forma de jogar? |
| P1 | Antes da demonstração pública | Um grupo novo consegue começar e terminar uma partida sem ajuda? |
| P2 | Antes de aceitar pagamentos, incluindo acesso antecipado | Conseguimos distribuir, atualizar e apoiar o jogo? |
| P3 | Após o lançamento | O que justifica voltar a jogar? |

## Menus e acesso pelo navegador · 0.4.12

- [x] Separar a criação de sala da entrada por código, com rede local e configuração direta em páginas próprias. Mostrar as opções de dificuldade e o número de adversários sem obrigar a percorrer os valores.
- [x] Criar a versão Web para computador com modo individual e salas privadas, pelo Unity Relay com WebSockets seguros. A ligação direta, o UPnP e os telemóveis na mesma sala continuam só nas aplicações. Ver [WEB_DEPLOYMENT](WEB_DEPLOYMENT.md).
- [x] Convite por link que preenche o código e pede confirmação antes de entrar. Os convites de retoma, o IP e os códigos de lugares privados ficam fora do link.
- [x] Medir descarga, reconexão e migração de anfitrião no computador de desenvolvimento. Resultados em [STATUS](STATUS.md).
- [ ] Publicar em `jogar.tugle.pt` e repetir os testes no endereço definitivo, com pessoas em redes diferentes.
- [ ] Testar em Safari e Chrome verdadeiros, e em telemóveis e tablets físicos. Até aqui só houve navegadores automatizados.
- [ ] Testar uma mesa mista com Windows.
- [ ] Antes de divulgar fora do grupo de amigos: retirar o `noindex` de `_headers`, acompanhar o consumo do Relay e decidir o que fazer perto do limite gratuito (50 jogadores ligados em média por mês).

## Progresso P1 da versão 0.4.11 para Windows

- [x] Compilar a versão 0.4.11 e testar a instalação isolada em inglês e a reinstalação em português, incluindo os atalhos e ícones. Assinatura digital adiada.
- [ ] Investigar o aviso recorrente de quatro alocações persistentes ao fechar o editor após compilar. Recolher as pilhas de chamadas e verificar se também ocorre no executável.
- [x] Validar 150 testes de edição e 109 de execução. Os testes incluem uma partida a solo até à vitória, o início de uma nova partida, a pausa com seis lugares e o regresso à configuração multijogador.
- [x] Adicionar «Jogar a solo» em português e «Single player» em inglês. Uma pessoa pode jogar sem rede contra um a cinco adversários. O menu pausa as decisões do computador. A partida termina ao sair.
- [x] Disponibilizar três dificuldades, com escolhas de construção, expansão, uso de cartas e negociação. Cada adversário recebe a vista filtrada do seu lugar. O computador dirige cada proposta a um parceiro e deixa passar uma ronda antes de voltar a propor.
- [x] Criar um [simulador reproduzível](../Tools/Simulation/README.md). As sementes 1 a 400 nas cinco dimensões de mapa produziram 2 000 vitórias em 2 000 partidas, sem comandos recusados nem bloqueios. A repetição com quatro e seis tarefas em paralelo produziu ficheiros idênticos.
- [ ] Validar o equilíbrio com pessoas. Em mesas mistas o nível Fácil venceu 131 de 2 665 participações, o Normal 764 de 2 668 e o Difícil 1 105 de 2 667. A dois, Normal e Difícil tiveram resultados semelhantes. Medir a espera real e ajustar o ritmo em partidas longas.

## Progresso P1 da versão 0.4.10 para Windows

- [x] Proteger a retoma de mãos no modo local. Quem troca de telemóvel ou retoma uma gravação usa o QR atual e o nome anterior. O anfitrião compara os seis caracteres no telemóvel da pessoa com o pedido no PC e aceita ou recusa. O pedido expira em 60 segundos. O regresso da sessão original cancela o pedido. A rede local continua a usar HTTP, pelo que deve ser de confiança.
- [x] Distinguir a sala privada Relay da partida rápida pública e explicar que o computador do anfitrião conhece todas as mãos. A configuração direta avisa que o código inclui o IP.
- [x] Gravar duas cópias do mesmo turno no mesmo ficheiro, com verificação de integridade e substituição atómica. O jogo continua a ler gravações da 0.4.9. As versões anteriores não leem as novas gravações. A redundância protege contra danos parciais, sem recuperar ficheiros apagados ou impedir adulterações deliberadas.
- [x] Simular uma troca pendente com três lugares, retomar por ordem inversa e rejeitar convites antigos ou já usados. Comparar o estado integral, cada vista privada e o relógio de resposta.
- [x] Confirmar que uma falha de escrita mantém a sala aberta e a gravação anterior intacta. Verificar danos numa ou nas duas cópias e truncagem.
- [ ] Repetir a retoma em redes físicas distintas, testar com Android e iOS reais e confirmar a leitura do pedido no sofá.
- [x] Concluir partidas por ligação direta no mesmo PC com 2, 3, 5 e 6 processos. Em cada partida, todos os processos concordaram no vencedor, nos pontos e na versão final. O teste com três processos incluiu saída de todos no turno 5 e regresso dos convidados em ordem inversa.
- [x] Repetir a instalação isolada em inglês e a reinstalação em português. O instalador 0.4.10 continua sem assinatura digital.

As verificações automáticas incluem 149 testes de edição e 107 de execução. Os testes com processos separados usam a ligação direta local. A simulação de troca pendente usa o motor de salas em memória. A página do telemóvel foi testada no Chrome com respostas simuladas.

## Progresso da versão 0.4.9 para Windows

- [x] [Amostras 3D e validação no tabuleiro](IDENTIDADE_PORTUGUESA.md) com quatro e seis jogadores. A avaliação por pessoas novas continua pendente.
- [x] Aplicar o castelo e as ondas da página do jogo ao executável, ao instalador, ao assistente e aos atalhos. A marca continua provisória.
- [x] Distribuir o [guia bilingue](../Tools/QuickStart.txt) e quatro avisos de licença dos tipos de letra.
- [x] Testar instalação em inglês e reinstalação em português numa pasta isolada, com verificação dos atalhos, do ícone e dos ficheiros principais.
- [x] Gerar o [inventário técnico inicial](INVENTARIO.csv) com SHA-256 dos ficheiros e versões dos pacotes. Regenerar com Python 3.11 ou superior através de `python Tools/inventory.py` depois de o Unity carregar os pacotes. Inclui fontes de desenvolvimento e divulgação. O inventário não comprova autoria ou direitos de distribuição.
- [ ] Arquivar comprovativos e validar as obrigações por componente, incluindo conteúdos gerados com IA. Verificar a assinatura digital, a atualização de uma instalação antiga, as gravações e a desinstalação num segundo computador.

### Como repetir a preparação para Windows

A partir da raiz, executar `Tools/build-brand.ps1` com PowerShell 7 para gerar os ícones a partir de `Landing/assets/hexoria.svg`. Confirmar que a versão em `Tools/Hexoria.iss` coincide com a versão do Unity. Compilar no Unity com **Hexoria → Build Windows** e executar `Build/Inno/ISCC.exe Tools/Hexoria.iss`. Preservar o AppId para que a atualização reconheça a instalação existente.

Executar `Tools/test-setup.ps1` para repetir o teste de instalação. O script compila uma variante com identificador separado, atalhos dentro da pasta de teste e sem registo do desinstalador. A validação do instalador público num PC independente continua pendente.

## P0 · Identidade, direitos e viabilidade

### Primeiras três tarefas

1. [x] Preparar uma amostra visual com uma aldeia, uma cidade e um porto de inspiração portuguesa. Comparar com a versão atual à distância normal da câmara.
2. [ ] Organizar uma partida com três pessoas em computadores e redes diferentes. Pedir a alguém que nunca tenha jogado que instale, crie a sala e convide o grupo. Registar dificuldades, tempo até à primeira jogada, duração, abandonos e vontade de repetir.
3. [ ] Verificar se os jogadores reconhecem a inspiração portuguesa e continuam a distinguir peças, jogadores, recursos, números e portos sem explicações adicionais.

### Marca e propriedade intelectual

A escolha do nome fica adiada. Quando for retomada, comparar três nomes da [lista de propostas](#propostas-de-nome). Já existe [outro Hexoria na Steam](https://store.steampowered.com/app/2345030/).

- [ ] Pesquisar grafias iguais e semelhantes na Steam, lojas móveis, jogos de tabuleiro, domínios, redes sociais, INPI e [TMview/EUIPO](https://www.euipo.europa.eu/help-centre/tm/faq-search-availability). Registar datas, territórios e resultados. Pedir revisão especializada antes de investir na marca.
- [ ] Rever com um especialista a proximidade ao CATAN, incluindo regras escritas, combinação de elementos, símbolos, tabuleiro, cartas e apresentação comercial. Documentar a criação independente e rever os elementos de risco.
- [ ] Inventariar código, pacotes Unity, modelos, texturas, tipos de letra, ilustrações, música, efeitos, vídeo e conteúdos gerados com IA. Arquivar origem, autor, comprovativos, direitos comerciais, obrigações de atribuição e permissões de redistribuição.
- [ ] Depois de aprovar a marca, preparar assinatura com texto, símbolo monocromático e ícones legíveis a 32 e 64 px. Atualizar loja, jogo e instalador sem perder gravações nem criar instalações duplicadas.

### Mecânicas arquivadas

Estas hipóteses ficam fora do plano atual. Ver também o [arquivo de ideias](IDENTIDADE_PORTUGUESA.md#arquivo-de-ideias-para-o-futuro).

| Hipótese | Pergunta para o teste |
|---|---|
| Objetivos de vitória económicos, territoriais ou comerciais | Há mais de uma estratégia viável até ao fim? |
| Piratas, invasores ou acontecimentos regionais | Quem sofre uma perda tem opções para reagir? |
| Estações e produção especializada | Vale a pena armazenar recursos para outra estação? |
| Preços que variam com a oferta e a procura | Os jogadores continuam a negociar entre si? |
| Edifícios especializados e melhorias | Duas vilas evoluem de formas diferentes? |
| Rotas terrestres e marítimas, rios, pontes e ilhas por descobrir | O mapa altera as escolhas de expansão? |
| Cartas de tecnologia e habilidades estratégicas | As cartas permitem planear jogadas futuras? |
| Civilizações com características próprias | A escolha inicial altera o estilo sem decidir o vencedor? |

### Público e custos

- [ ] Testar a proposta de uma noite de jogos com uma cópia no PC ligado à televisão e um QR para cada participante abrir a interface no navegador, sem instalar uma aplicação.
- [ ] Comparar com grupos que jogam à distância. Perguntar quem compraria, quanto pagaria e se a compra de várias cópias impede o grupo de jogar.
- [ ] Estimar custos de Unity, Relay, alojamento, apoio, licenças, assinatura, localização, impostos, comissões e reembolsos em cenários de procura baixa, média e alta. Calcular quantas vendas líquidas cobrem os custos e definir alertas de consumo.

**Critério de passagem** — Identidade portuguesa reconhecível, tabuleiro legível, regras preservadas, riscos legais identificados e orçamento inicial.

## P1 · Tornar o jogo demonstrável

### Multijogador, gravações e segurança

Já existem salas por código, partida rápida, ligação direta, migração via Relay e gravação manual. Na 0.4.8, três processos no mesmo PC passaram os testes de retoma por Relay e ligação direta local. Repetir em redes físicas diferentes.

- [ ] Testar 2, 3, 5 e 6 jogadores até à vitória. Cobrir Relay, ligação direta com UPnP, configuração manual e rede local. Testar falhas de porta, convites inválidos ou expirados e redes sem encaminhamento disponível.
- [ ] Medir latência e tempo de recuperação. Mostrar estado da ligação, contagem para reconexão automática e instruções quando falhar. Reduzir a espera na migração por queda abrupta do anfitrião via Relay e repetir o teste.
- [ ] Simular saída voluntária e queda do anfitrião, quebra temporária de um convidado e regresso durante uma troca. Confirmar um único sucessor no Relay, sem recuo de turno nem duplicação de recursos.
- [ ] Guardar durante uma troca, fechar todos os jogos e voltar por ordem inversa. Comparar mãos, cartas, lugares, relógios e proposta. Testar convites reutilizados, gravação danificada e falha de escrita sem encerrar a partida.
- [ ] Validar ações, dados, cartas e recursos no anfitrião. Testar muitas propostas simultâneas e garantir que histórico, erros e relatórios não divulgam mãos ou códigos. Explicar a confiança depositada no anfitrião e a exposição do endereço IP no modo direto.
- [ ] Apresentar salas públicas e privadas de forma clara. Avaliar nome e palavra-passe opcionais, mantendo o acesso por código. Acrescentar revanche com o mesmo grupo.

### Jogar sozinho e equilibrar as partidas

- [ ] Preencher lugares em salas multijogador antes do início e permitir que um bot substitua alguém que abandona. Definir o que acontece quando o jogador regressa.
- [ ] Separar os perfis de negociação, construção e expansão da dificuldade. Testar ofertas e contrapropostas com pessoas.
- [ ] Rever os casos extremos da simulação com pessoas, incluindo o mapa de dois jogadores com a semente 90, que demorou 152 turnos.
- [ ] Medir a espera com cinco e seis jogadores. Agilizar respostas às trocas e testar limites de tempo sem emparelhar turnos.

### Primeira partida, acessibilidade e telemóveis

- [ ] Distinguir os modos no menu e criar um tutorial jogável que inclua colocação, produção, negociação, construção e vitória. Permitir saltar ou repetir cada lição.
- [ ] Mostrar custos, locais válidos, motivos de ações bloqueadas, ajuda contextual e histórico sem dados privados. Melhorar a leitura das cartas e dos recursos.
- [ ] Oferecer símbolos além da cor, modo para daltonismo, escala de interface, resolução, qualidade gráfica e controlos configuráveis. Avaliar comando e toque no PC.
- [ ] Testar telemóveis Android e iOS reais, idiomas mistos, zoom com dois dedos, perda de Wi-Fi e retoma com QR novo. Validar no equipamento real o fluxo de confirmação do anfitrião implementado na 0.4.10.
- [ ] Validar uma partida na televisão à distância de um sofá. O ecrã público deve mostrar a ação em curso sem revelar cartas privadas.

**Critério de passagem** — Pelo menos três grupos novos terminam uma partida sem intervenção da equipa. Registar versão, dispositivos, redes, problemas e correções. Repetir os casos que falharam.

## P2 · Preparar a venda e o apoio aos jogadores

### Acabamento e desempenho

- [ ] Animar construções, recolha de recursos, negociações e roubos sem revelar cartas. Destacar regiões produtivas e melhorar o lançamento físico dos dados. Permitir acelerar animações.
- [ ] Dar movimento a personagens e animais, suavizar transições e apresentar estatísticas e gráficos no ecrã de vitória.
- [ ] Rever música original, ambiente e efeitos com auscultadores, colunas e televisão. Verificar repetições, volumes independentes e opção de silêncio.
- [ ] Definir requisitos mínimos e recomendados. Medir tempo de carregamento, memória e fluidez em vários computadores, placas gráficas e formatos de ecrã. Apontar para 60 imagens por segundo no equipamento recomendado.

### Distribuição e operação

- [ ] Preparar Windows primeiro. Testar instalação limpa, atalhos, assinatura digital do executável e instalador, atualização automática, reversão e desinstalação noutro PC. Só anunciar macOS e Linux depois de validar cada versão.
- [ ] Testar migração de gravações antigas com cópias de segurança. Bloquear versões de rede incompatíveis com uma mensagem útil. Validar o efeito da mudança de nome nos dados locais.
- [ ] Preparar Steamworks, convites pela lista de amigos, arranque offline, distribuição de atualizações e testes privados. Confirmar custos, prazos, questionários de conteúdo e declarações sobre IA no [Steam Direct](https://partner.steamgames.com/steamdirect).
- [ ] Inventariar os dados tratados, finalidade, fundamento, terceiros, conservação e eliminação. Rever [RGPD](https://eur-lex.europa.eu/eli/reg/2016/679/pt), privacidade, termos de utilização, obrigações fiscais e direitos do consumidor com apoio especializado.
- [ ] Criar canal de suporte, perguntas frequentes e relatórios de erro com dados mínimos. Definir quem responde a incidentes, como distribuir correções urgentes e como recuperar uma versão estável.

### Loja, demonstração e preço

- [ ] Criar página oficial e página Steam em inglês e português de Portugal. Preparar imagens de capa, capturas reais, requisitos e trailer com negociação, uma jogada decisiva e o modo de sala com QR.
- [ ] Publicar demonstração gratuita e organizar beta externa. Medir conclusão do tutorial, partidas terminadas, problemas de ligação, pedidos de apoio e intenção de compra. Corrigir bloqueios antes de aceitar pagamentos.
- [ ] Testar preços com o público e rever os custos por grupo. Avaliar um passe de convidado (Friend Pass) com limites claros. Evitar publicidade, subscrições e vantagens competitivas pagas.

| Oferta | Hipótese de preço |
|---|---:|
| Demonstração | Grátis |
| Acesso antecipado, caso faça sentido | 9,99 € |
| Jogo completo | 14,99 € |
| Expansão | 4,99 € a 7,99 € |
| Conjunto cosmético | 1,99 € a 3,99 € |

**Critério de lançamento** — Sem falhas conhecidas que impeçam terminar partidas, exponham mãos a outros convidados ou destruam gravações. Instalação e atualização verificadas, direitos e custos revistos, apoio disponível e funcionalidades anunciadas comprovadas na versão a vender.

## P3 · Longevidade e expansão

- [ ] Perfis, estatísticas permanentes, conquistas Steam, desafios semanais e campanha individual.
- [ ] Cores, peças, construções e dados personalizáveis, com estilos desbloqueáveis.
- [ ] Mapas feitos à mão, editor, partilha via Steam Workshop, modos alternativos, regras configuráveis e gestor de expansões.
- [ ] Chat com moderação, reações rápidas, emojis e espectadores sem acesso às mãos. Avaliar anulação apenas quando não revelar informação nova.
- [ ] Ciclo opcional de dia e noite e meteorologia com controlo de desempenho e legibilidade.
- [ ] Avaliar um servidor dedicado antes de introduzir classificações competitivas. Comparar custo por partida, resistência à manipulação e continuidade quando o anfitrião sai.
- [ ] Escolher a primeira expansão com base nas mecânicas mais repetidas voluntariamente pelos grupos de teste.

## Sequência de trabalho e estimativas

Intervalos iniciais de planeamento. Rever depois dos primeiros testes. Algumas fases podem decorrer em paralelo. A prioridade indica quando uma tarefa tem de estar pronta.

| Fase | Entrega | Semanas |
|---|---|---:|
| 1 | Direção artística portuguesa e verificação de legibilidade | 2–4 |
| 2 | Estabilidade em redes reais | 2–4 |
| 3 | Adversários e modo individual | 4–8 |
| 4 | Tutorial, interface e acessibilidade | 3–5 |
| 5 | Validação do equilíbrio e da experiência atual | A estimar |
| 6 | Steam e funcionalidades sociais essenciais | 3–5 |
| 7 | Acabamento visual e sonoro | 3–5 |
| 8 | Beta pública, divulgação e lançamento | 4–8 |

## Propostas de nome

<img src="images/emblema-porto.png" alt="Vila costeira sob uma vela, rodeada por uma onda e uma moldura hexagonal" width="220">

O [emblema sem texto](images/emblema-porto.png) é uma proposta visual. A pesquisa preliminar de Portovela não encontrou o nome exato na Steam, no INPI português ou no TMview. A pesquisa aproximada no TMview encontrou duas marcas portuguesas PORTOVELLA nas classes 33 e 43. A pesquisa fonética do INPI ficou por concluir. Repetir a verificação antes de escolher uma marca.

| Nome | Ideia central |
|---|---|
| **Portovela** | Nome curto com sonoridade portuguesa. O porto e a vela já aparecem no símbolo. |
| **Pacts & Ports** | Destaca o comércio e os acordos entre amigos. |
| **Sal e Selo** | O sal das rotas marítimas e o selo que fecha um contrato. |
| **Tidebound Towns** | Povoações ligadas pelas marés. |
| **Maré de Pactos** | A negociação muda o rumo da partida. |
| **Hearth & Harbour** | A vila que construímos e o porto que nos liga aos outros. |
| **Velamar** | Nome de um arquipélago onde podem decorrer várias campanhas. |
| **The Harbour Table** | Evoca uma noite de jogo à volta da mesa. |
| **Cartas de Marear** | Duplo sentido entre cartas de jogo e mapas de navegação. |
| **Saltwind Isles** | Exploração e descoberta de ilhas. |

Testar cada finalista em voz alta em inglês e português. Pedir a cada participante que o escreva depois de o ouvir e que o recorde no dia seguinte. Confirmar se o nome sugere o tipo de jogo que o grupo acabou de jogar.
