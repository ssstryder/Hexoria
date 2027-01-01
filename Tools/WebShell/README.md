# Página do Hexoria no navegador

Esta pasta tem a página que recebe o jogo. Como tudo funciona, se compila, testa e publica está em [Docs/WEB_DEPLOYMENT.md](../../Docs/WEB_DEPLOYMENT.md).

Com o Unity 6000.7.1f1 e o [Node.js](https://nodejs.org) 22 ou mais recente, em macOS ou Windows:

1. No Unity, **Hexoria → Build Web**. Escreve `Build/WebGL`.
2. Na raiz do projeto, prepara o site em `Build/WebSite`:

```bash
node Tools/WebShell/pack.mjs
```

3. Experimenta no computador em `http://127.0.0.1:8080/`, com as mesmas regras do alojamento:

```bash
node Tools/WebTest/serve.mjs
```

Abrir `index.html` diretamente do disco não funciona.

## Ficheiros

- `index.html`, `game.css`, `game.js`: página de entrada, descarga, avisos e ecrã inteiro.
- `pulse.js`: mantém a partida viva quando o anfitrião muda de separador.
- `_headers`: segurança e cache, lido pela Cloudflare Pages.
- `pack.mjs`: junta a página com a compilação, divide ficheiros grandes e confirma os limites do alojamento.
- `assets/`: imagens e letras da página. `card.jpg` é a imagem que aparece quando se partilha o link.
