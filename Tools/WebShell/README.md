# Hexoria no navegador

## Preparar a versão

1. No Unity, seleciona o destino Web e usa **Hexoria → Build Web**. A compilação usa o modelo Default, ficheiros com nomes derivados do conteúdo e descompressão pelo carregador do Unity.
2. Na raiz do projeto, executa o comando abaixo em PowerShell 7. A origem é `Build/WebGL`. O script lê os nomes de ficheiro e a versão do jogo no HTML gerado pelo Unity.

```powershell
pwsh -NoProfile -File Tools/WebShell/Pack.ps1
```

O resultado fica em `Build/WebSite`. Para cada lançamento também podes indicar uma pasta nova com `-Destination Build/WebSite-0.5.0`. Reutilizar uma pasta atualiza os ficheiros ativos e preserva os anteriores, incluindo versões antigas com nomes diferentes.

## Verificar no computador

```powershell
python -m http.server 8080 --bind 127.0.0.1 --directory Build/WebSite
```

Abre [o jogo local](http://127.0.0.1:8080/) num navegador de computador. Abrir o ficheiro HTML diretamente impede o carregamento. Este endereço serve apenas para testar no próprio computador.

Confirma a barra de progresso, os idiomas da página, o ecrã inteiro e a partida a solo. O seletor EN / PT-PT controla a página de carregamento. Dentro do jogo, escolhe o idioma nas definições.

## Publicar no domínio

- Usa alojamento estático com HTTPS. Para preservar um site existente, cria um subdomínio dedicado ou uma pasta como `/hexoria/`. Aponta o subdomínio para o alojamento de acordo com as indicações do fornecedor e ativa o certificado HTTPS antes de enviar convites.
- Publica o **conteúdo** da pasta de destino com os nomes originais. A página deve abrir em `https://jogar.exemplo.pt/` ou `https://exemplo.pt/hexoria/`. Mantém a barra final nos endereços de pastas para resolver corretamente os caminhos relativos.
- Serve os ficheiros `.unityweb` como dados binários (`application/octet-stream`), sem acrescentar `Content-Encoding` aos bytes já comprimidos pelo Unity. Serve `.js` como JavaScript e `.css` como CSS. Os pedidos de ficheiros em falta devem devolver 404 em vez do HTML da página inicial.
- Confirma o limite por ficheiro do alojamento, sobretudo para os dados do jogo. Publica os recursos antes de atualizar `index.html` e `hexoria-build.js`. Faz o navegador revalidar estes dois ficheiros e `game.js` e `game.css` em cada visita. Reserva a cache longa para ficheiros cujo nome muda com o conteúdo.
- Evita redirecionamentos que percam o fragmento `#room=…`. A página deixa esse fragmento intacto para o jogo. Partilha o convite apenas com as pessoas que vão jogar.

## Validar o multijogador

No endereço HTTPS definitivo, cria uma sala privada num computador e abre o convite noutro perfil de navegador ou computador. Confirma que o convidado vê o código certo, escolhe o nome e consegue entrar. Inicia uma partida e verifica se os dois jogadores veem as jogadas. Se o carregamento falhar, verifica os pedidos de `Build/` no separador Rede do navegador. Se apenas as salas falharem, verifica o acesso aos serviços do Unity e às ligações WebSocket seguras.
## Cloudflare Pages em jogar.tugle.pt

1. Compila o destino Web com **Hexoria → Build Web**. A partir da raiz do repositório, executa `pwsh -NoProfile -File Tools/WebShell/Pages.ps1`. O script cria uma pasta nova, inclui as licenças de fontes, valida os limites do envio pelo painel e verifica o conteúdo de `Build/Hexoria-Pages.zip`.
2. Entra na conta Cloudflare que gere a zona `tugle.pt`. Em **Workers & Pages**, cria um projeto **Pages** com [Direct Upload](https://developers.cloudflare.com/pages/get-started/direct-upload/). Escolhe um nome disponível e envia o ZIP. O envio direto permite novas versões pelo painel ou via Wrangler. Para integração automática com Git será necessário criar outro projeto.
3. No endereço atribuído pelo Pages, confirma que o jogo abre e cria uma sala privada. No projeto, abre **Custom domains**, adiciona `jogar.tugle.pt` e confirma apenas o registo deste subdomínio. Se a zona pertencer a outra conta, primeiro associa o nome ao projeto e só depois cria um CNAME `jogar` para o nome exato atribuído em `pages.dev` na zona DNS ativa. Segue as [instruções da Cloudflare](https://developers.cloudflare.com/pages/configuration/custom-domains/). Preserva os servidores DNS e os registos do domínio principal, www e email.
4. Espera pelo estado ativo e pelo certificado HTTPS. Abre o jogo no subdomínio definitivo antes de gerar convites. Em **Multijogador → Criar sala → Criar sala privada**, escolhe **Copiar link de convite**. O link contém o código da sala no fragmento. O convidado ainda tem de confirmar a entrada. Não publiques o link nem partilhes os códigos privados de retoma.
5. Cada pessoa deve usar o seu próprio perfil de navegador. Mantém o separador do anfitrião aberto. O navegador pode reduzir a frequência de execução em segundo plano. As salas requerem os serviços Unity mesmo que o alojamento seja gratuito. Acompanha a utilização do Relay na conta Unity.

O envio pelo painel aceita até 1 000 ficheiros com o máximo de 25 MiB por ficheiro. O script interrompe a preparação se algum destes limites for ultrapassado. A opção de idioma no carregamento também escolhe o idioma inicial no jogo.
