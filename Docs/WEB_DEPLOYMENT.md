# Hexoria no navegador

Como a versão Web funciona, se compila, se testa e se publica em `https://jogar.tugle.pt`. Escrito para a 0.4.12 com o Unity 6000.7.1f1. Os limites e preços dos serviços foram confirmados nas páginas oficiais em dezembro de 2026.

## Como funciona

```
navegador do anfitrião ── WebSocket seguro ──┐
navegador do convidado ── WebSocket seguro ──┼── Unity Relay (só reencaminha)
aplicação Windows ou Mac ────── DTLS/UDP ────┘
        todos ── HTTPS ── Unity Lobby e Authentication (código da sala, jogador anónimo)
        navegadores ── HTTPS ── Cloudflare Pages (ficheiros do jogo, nada mais)
```

- **Não há servidor nosso.** O navegador do anfitrião corre a partida e guarda todas as mãos. Os outros recebem apenas o que podem ver.
- **O convite é o endereço da página:** `https://jogar.tugle.pt/#room=CÓDIGO`. A parte a seguir a `#` nunca é enviada ao alojamento. Quem abre o link escolhe o nome e confirma.
- **Recarregar a página** durante uma partida devolve o jogador ao mesmo lugar, sem perguntas. Enquanto a partida decorre, o código sozinho já não deixa entrar ninguém: a sala fica com uma palavra-passe que só os jogadores sentados conhecem.
- **Se o anfitrião fechar o separador**, a página avisa o serviço de salas ao sair e outro jogador continua a partida. Nos testes demorou cerca de 3 segundos.
- **Se o anfitrião mudar de separador**, o navegador para o desenho e abranda os relógios. Um *worker* (`pulse.js`) mantém o ritmo e a partida continua para os outros.
- **Dois separadores do mesmo navegador** contam como dois jogadores. Cada um tem o seu lugar guardado, no `localStorage` do navegador.
- **Na sala de espera** ainda não há lugares guardados. Quem recarrega volta ao convite e entra outra vez. Uma sala com uma só pessoa fecha quando essa pessoa sai, e por isso a página pergunta antes de fechar.

### O que existe onde

| Ficheiro | Função |
|---|---|
| `Tools/WebShell/index.html`, `game.css`, `game.js` | Página de entrada, descarga com progresso, avisos, ecrã inteiro |
| `Tools/WebShell/pulse.js` | Ritmo do jogo com o separador escondido |
| `Tools/WebShell/_headers` | Regras de segurança e de cache para a Cloudflare |
| `Tools/WebShell/pack.mjs` | Transforma a compilação do Unity no site a publicar |
| `Hexoria/Assets/Scripts/Online/PageLink.cs`, `HexoriaPage.jslib` | O que o jogo pede à página: perfil do separador, código da sala, aviso de saída |
| `Hexoria/Assets/Scripts/UI/Online/BrowserBridge.cs`, `HexoriaBrowser.jslib` | Copiar o convite, idioma, aviso antes de sair |
| `Hexoria/Assets/Editor/HexoriaImportRules.cs` | Cartas e música mais leves, só para a Web |
| `Tools/WebTest/` | Testes automáticos em navegadores reais |

## Compilar

Precisas do Unity 6000.7.1f1 com **Web Build Support** e de [Node.js](https://nodejs.org) 22 ou mais recente. Funciona em macOS e em Windows. Fecha o projeto no editor antes de usar a linha de comandos.

```bash
Tools/unity.sh run Hexoria.Editor.HexoriaBuild.Web -buildTarget WebGL
```

```bash
node Tools/WebShell/pack.mjs
```

O primeiro comando escreve `Build/WebGL`. No Windows usa o menu **Hexoria → Build Web**. O segundo cria `Build/WebSite`, pronto a publicar: lê os nomes dos ficheiros na página do Unity, divide os que passam de 16 MB, confirma que as partes dão o ficheiro original e para se algum limite da Cloudflare for ultrapassado.

Mudar de Mac ou Windows para Web obriga o Unity a reimportar as cartas e o som, porque a Web usa cópias mais leves. Para não perder esse tempo, compila a Web numa cópia do projeto (`HEXORIA_PROJECT=caminho`). O resultado fica então ao lado dessa cópia, em `caminho/../Build/WebGL`, e é essa a pasta a dar ao `pack.mjs`.

## Testar

```bash
cd Tools/WebTest && npm install && npx playwright install chromium webkit firefox
```

Os testes usam uma compilação própria (**Hexoria → Build Web (Browser tests)**, para `Build/WebGLTest`), que tem uma sonda para saber onde estão os botões. O rato e o teclado são verdadeiros. Essa compilação nunca se publica, e o `pack.mjs` recusa-a sem a opção `--test`. Nenhum teste faz som.

```bash
node Tools/WebShell/pack.mjs Build/WebGLTest Build/WebSiteTest --test
```

| Teste | O que prova | Rede |
|---|---|---|
| `smoke.mjs` | A versão a publicar abre sem erros, e da segunda vez usa a cache | só local |
| `phone.mjs` | Telemóvel e tablet simulados: aviso para rodar, toques, dois dedos | só local |
| `solo.mjs` | Menus, definições, câmara, colocação à mão, partida a solo até à vitória | só local |
| `rooms.mjs` | Três jogadores: sala, link, código, tabuleiro igual, mãos privadas, quebra de ligação, vitória | **Relay verdadeiro** |
| `waiting.mjs` | Recarregar antes de a partida começar: convidado, anfitrião, aviso de saída perdido | **Relay verdadeiro** |
| `recovery.mjs` | Recarregar na partida, estranho recusado, anfitrião que fecha ou sai, regresso ao lugar | **Relay verdadeiro** |
| `save.mjs` | Guardar, fechar tudo, retomar com convites pessoais | **Relay verdadeiro** |
| `tabs.mjs` | Dois separadores, anfitrião com o separador escondido mais de um minuto, recarregar e fechar cada um | **Relay verdadeiro** |
| `native.mjs` | Aplicação de Mac e navegadores à mesma mesa, nos dois sentidos | **Relay verdadeiro** |

Nos testes com Relay verdadeiro, a página vem do próprio computador e todos os jogadores estão na mesma rede. **Falta sempre o teste final com pessoas em redes diferentes**, no endereço publicado.

## Publicar na Cloudflare Pages

A Cloudflare recomenda hoje o Workers para sites novos, mas o Pages com envio direto continua disponível, é gratuito e chega para isto.

### Primeira vez

1. Entra em [dash.cloudflare.com](https://dash.cloudflare.com) com a conta que gere `tugle.pt`.
2. **Workers & Pages → Create → Pages → Upload assets** (os nomes podem variar um pouco). Nome do projeto: `hexoria`.
3. Arrasta a pasta `Build/WebSite` e carrega em **Deploy site**.
4. Abre o endereço `….pages.dev` que aparece e cria uma sala. Confirma que um amigo consegue entrar.
5. No projeto: **Custom domains → Set up a custom domain → `jogar.tugle.pt`**. A Cloudflare propõe **um** registo novo, `CNAME jogar`. Aceita só esse.
6. Espera que o estado passe a **Active** e abre `https://jogar.tugle.pt`.

Não mudes os servidores DNS, nem os registos de `tugle.pt`, `www` ou email (`MX`, `TXT`). Nada disto precisa deles. Um projeto criado com envio direto não pode passar mais tarde a publicar sozinho a partir do GitHub: seria preciso criar outro.

### Versões seguintes

No projeto, **Create new deployment** e arrasta a pasta nova. Em alternativa, pela linha de comandos, depois de `npx wrangler login`:

```bash
npx wrangler pages deploy Build/WebSite --project-name hexoria
```

Publica quando ninguém estiver a jogar. Quem tem a página aberta continua na versão antiga, e **todos à mesma mesa têm de ter a mesma versão**. Em **Deployments** podes voltar a uma versão anterior com **Rollback**.

### Confirmar depois de publicar

- [ ] `https://jogar.tugle.pt` abre com cadeado, em Chrome e em Safari.
- [ ] `curl -sI https://jogar.tugle.pt/` mostra `content-security-policy` e `x-frame-options`.
- [ ] Um ficheiro de `Build/` mostra `cache-control: public, max-age=31536000, immutable`.
- [ ] `https://jogar.tugle.pt/Build/nao-existe` responde 404, e não a página inicial.
- [ ] Dois computadores em **redes diferentes** (por exemplo, um com dados móveis) jogam pelo link.
- [ ] `https://tugle.pt`, `www` e o email continuam iguais.

## Limites e custos

| Serviço | Grátis | Depois |
|---|---|---|
| Cloudflare Pages | Tráfego de ficheiros estáticos sem limite, 25 MiB por ficheiro, 500 publicações por mês, 1000 ficheiros pelo painel | Não é preciso plano pago |
| Unity Relay | Média mensal de 50 jogadores ligados ao mesmo tempo, 3 GiB por jogador até 150 GiB por mês | 0,16 USD por jogador médio extra, 0,09 USD por GiB na Europa |
| Unity Lobby e Authentication | Chega para este uso | Ver [preços](https://unity.com/products/gaming-services/pricing) |

Uma visita nova descarrega cerca de 28 MB. Sem forma de pagamento na Unity, ultrapassar o nível gratuito pode suspender as salas até ao mês seguinte, mas não gera custos. Acompanha em **Unity Dashboard → Relay**.

## Resolver problemas

| Sintoma | Causa provável |
|---|---|
| «Sala não encontrada» para todos, e a consola fala em *Content Security Policy* | A regra `connect-src` em `_headers` tem de permitir `wss://*.unity3d.com:*`. O Relay não usa a porta habitual |
| «Sala não encontrada» para uma pessoa | O anfitrião fechou a sala, ou a pessoa tem outra versão do jogo. Recarregar a página |
| «Esta partida já começou» | A partida decorre e essa pessoa não tem lugar nela |
| A descarga para a meio | Um ficheiro de `Build/` não foi enviado. Publicar de novo a pasta inteira |
| O jogo abre a partir do disco mas não carrega | Abrir `index.html` diretamente não funciona. Usar `node Tools/WebTest/serve.mjs` |
| Não há som ao abrir | Os navegadores só deixam tocar depois do primeiro clique |
| Redes de empresas ou escolas | Algumas bloqueiam WebSockets para portas altas. Experimentar com dados móveis |
| Mudou um ficheiro e continua o antigo | Os ficheiros de `Build/` mudam de nome com o conteúdo. Recarregar a página basta |
