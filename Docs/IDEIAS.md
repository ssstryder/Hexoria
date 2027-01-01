# Ideias e trabalho que falta

**Direção atual** — [Identidade portuguesa](IDENTIDADE_PORTUGUESA.md) com as regras e os recursos atuais. O nome definitivo fica por escolher. As sugestões de novas mecânicas nesse documento ficam arquivadas.

Começar por uma partida com amigos em computadores diferentes e corrigir os problemas encontrados.
Depois, a ordem sugerida é desenvolver o modo individual, melhorar a interface, personalizar partidas,
adicionar funcionalidades sociais e, por fim, criar expansões.
O que já funciona está em [STATUS.md](STATUS.md) e as fases do projeto em [DEVELOPMENT_PLAN.md](DEVELOPMENT_PLAN.md).
Quando uma ideia ficar feita, marca-a com `[x]`.

## 1. Estabilidade e partidas com amigos — prioridade alta

Manter os turnos individuais, incluindo nas partidas com cinco ou seis jogadores.

- [x] Ligar o Hexoria ao Unity Cloud e criar salas privadas com código através do Unity Relay
- [x] Criar uma sala direta com código de sessão e validar o convite no computador do anfitrião, sem Relay
- [x] Pedir o IPv4 público e uma porta UDP temporária ao router por UPnP
- [x] Confirmar a deteção automática, renovação e remoção da porta UDP 7777 num router real
- [ ] Testar um código direto entre duas redes distintas com IPv4 público e a porta UDP 7777 acessível
- [x] Concluir partidas pelo Relay com dois e seis jogadores automáticos no mesmo PC e confirmar que todos obtêm o mesmo resultado
- [ ] Instalar o jogo noutro PC e jogar uma partida completa com amigos em redes diferentes, desde o convite por código até à vitória
- [ ] Avaliar a clareza das regras, o equilíbrio dos mapas, a duração da partida e a espera entre turnos
- [ ] Registar e corrigir os problemas encontrados e repetir as jogadas afetadas
- [x] Testar uma quebra temporária da ligação de um convidado ao Relay com três processos no mesmo PC
- [x] Melhorar as mensagens de erro para códigos inválidos, salas indisponíveis e falhas de ligação
- [x] Mostrar o tempo restante para tentar recuperar a ligação na sala e durante a partida
- [ ] Confirmar em dois computadores que a contagem para ao recuperar a ligação e que o jogador mantém a mão e o lugar
- [x] Testar a partida rápida numa fila vazia e a entrada numa sala compatível já aberta
- [x] Permitir retomar uma partida online depois de todos fecharem o jogo (0.4.8, gravação manual pelo anfitrião)
- [x] Automatizar o teste de transferência de anfitrião com três jogadores via Relay, por saída voluntária e por queda do processo
- [x] Recuperar a partida a partir da cópia cifrada que acompanha cada jogada
- [x] Validar com três jogadores a saída voluntária e a queda do anfitrião. Confirmar mãos, lugares, turno e continuação até à vitória
- [x] Manter a sessão ao recuperar o transporte e verificar os erros de ligação aos eventos da sala durante a espera
- [ ] Reduzir Disconnect Host Migration Time no painel da Unity e repetir a queda abrupta (130 segundos na versão 0.4.4)
- [ ] Avaliar um servidor dedicado para manter a partida ativa e impedir que o anfitrião manipule o estado do jogo

## 2. Telemóveis, idiomas e som

- [ ] A página nova num telemóvel real, sobretudo aproximar o mapa com dois dedos
- [ ] Ouvir a música e os sons com atenção; até agora só foram medidos

- [x] Inglês por predefinição e português de Portugal à escolha, incluindo as cartas e a página dos telemóveis
- [ ] Jogar com telemóveis reais em idiomas diferentes e verificar a legibilidade das cartas e dos avisos
- [x] Guardar e retomar a partida local com telemóveis
- [ ] Fechar o jogo com uma troca pendente, voltar a ligar os telemóveis por outra ordem com o novo código QR e confirmar as mãos e a proposta

## 3. Adversários controlados pelo computador (Fase 5)

- [ ] Criar um modo individual contra adversários controlados pelo computador
- [ ] Permitir preencher lugares vazios com bots antes de começar
- [ ] Permitir que um bot assuma o lugar de um jogador que abandone a partida
- [ ] Implementar três níveis de dificuldade (fácil, médio e difícil), usando apenas a informação acessível a cada jogador
- [ ] Ensinar os bots a negociar, avaliar contrapropostas e adaptar a estratégia de construção
- [ ] Muitas partidas entre eles, para medir o equilíbrio dos mapas e a duração dos turnos

## 4. Interface, aprendizagem e animações (Fase 5)

- [ ] Melhorar o menu principal e tornar mais fácil distinguir os modos de jogo
- [ ] Criar um tutorial interativo para a primeira partida
- [ ] Melhorar a legibilidade das cartas, dos recursos disponíveis e dos custos de construção
- [ ] Melhorar as animações de construção de aldeias e cidades
- [ ] Animar o roubo de recursos pelo ladrão sem revelar a carta aos restantes jogadores
- [ ] Destacar os terrenos que produzem recursos após cada lançamento dos dados
- [ ] Permitir consultar um histórico detalhado das jogadas sem revelar informação privada
- [ ] Mostrar estatísticas e gráficos no ecrã de vitória
- [ ] Permitir personalizar o aspeto das peças e dos dados

## 5. Regras personalizadas e expansões (Fase 5)

- [x] Escolher o nome do jogador e configurar o limite de tempo dos turnos na sala multijogador
- [ ] Permitir que cada jogador escolha a sua cor
- [ ] Definir os pontos necessários para ganhar
- [ ] Ativar ou desativar regras opcionais antes de começar e mostrar a seleção a todos na sala
- [ ] Ajustar a frequência com que o ladrão entra em ação
- [ ] Escolher entre mapas predefinidos e mapas gerados
- [ ] Um gestor de expansões e uma primeira expansão de exemplo
- [ ] Mapas feitos à mão; hoje são todos gerados

## 6. Comunidade e outras funcionalidades (Fase 5)

- [ ] Chat durante a partida
- [ ] Reações rápidas e emojis
- [ ] Perfis com estatísticas individuais
- [ ] Lista de amigos e convites diretos
- [ ] Modo espectador
- [ ] Opção de jogar uma revanche com o mesmo grupo
- [ ] Anular uma jogada
- [ ] Jogar com toque ou comando no próprio jogo

## 7. Lançamento (Fase 6)

- [x] Criar um instalador para Windows com atalhos e desinstalador
- [ ] Testar a instalação, atualização e desinstalação noutro computador
- [ ] Implementar atualizações automáticas
- [ ] Assinar digitalmente o instalador
- [ ] Otimizar para computadores menos potentes e medir o desempenho em diferentes placas gráficas e formatos de ecrã, com o objetivo de 60 imagens por segundo
- [ ] Fazer testes de esforço do multijogador, incluindo muitas propostas de troca em simultâneo
- [ ] Avaliar os custos dos serviços Unity antes de abrir a partida rápida ao público
- [ ] Preparar versões finais para Windows, macOS e Linux
- [ ] Verificação legal do nome e do texto das regras
- [ ] Avaliar um lançamento na Steam e preparar a página da loja se avançar
