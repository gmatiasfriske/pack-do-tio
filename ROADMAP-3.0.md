# Roadmap — Pack do Tio 3.0

> Planejamento da próxima versão. Nada aqui está implementado ainda.
> Compatibilidade alvo: Project Jade MMO **v0.53** (revalidar com REA se o jogo atualizar).

## 1. Modo 3D com alternância 2D/3D

- O mod antigo deixava o jogo em 3D fixo; o nosso terá **alternância**.
- Tecla/atalho para ligar/desligar (ex.: `F6`) + opção persistida no `config.json`.
- Melhorias nos controles de câmera:
  - orbitar com o mouse (botão direito ou Alt + mouse);
  - zoom com scroll;
  - inclinação/pitch limitada;
  - distância mínima/máxima;
  - resetar câmera.
- Áreas a investigar com REA:
  - câmera principal / `Camera.main`, projeção perspectiva vs. ortográfica;
  - `SimpleMove.localCamera`;
  - pipeline de render 2D do jogo (sprites/billboards) e como o mod antigo fazia;
  - colisão da câmera com o cenário.
- Cuidados: performance, não quebrar o minimapa, não afetar combate.

## 2. Botão +10 pontos de status

- Quando o jogador reseta os atributos, distribuir ponto a ponto é lento.
- Adicionar um botão que soma **10 pontos por clique** (e, se fizer sentido, um "x10" = 100).
- Já existe o `AttributePlusTenModule` (`JadeCharacterPanels.InitializeAttributeActions`);
  verificar se ele já faz +10 e melhorar a UX (botão visível, repetição ao segurar, confirmação).
- Áreas: `JadeCharacterPanels.InitializeAttributeActions`, botões de atributo, limites de pontos.

## 3. "Mandar mensagem privada" no menu do botão direito

- Hoje o menu do botão direito em um jogador (`JadePlayerContextMenu`) tem ações como
  Inspecionar, Convidar para party, Adicionar amigo, mas **não** tem "Mandar mensagem privada".
- Objetivo: adicionar essa opção no menu.
- Como implementar:
  - `JadePlayerContextMenu` (métodos `RefreshLabels`, `ShowChatNameActions`,
    `ShowFriendActions`, `ShowPartyMemberActions`, campos `actions`, `labels`, `names`,
    `chatPlayerName`, `playerName`, `target`).
  - Descobrir o nome do alvo (`chatPlayerName` para nomes do chat; `playerName`/`target`
    para jogadores no mundo).
  - Ao clicar, chamar `JadeClientUI.BeginWhisper(nome)`.
  - O patch de `BeginWhisper` que já existe no 2.0 registra o contato, força o canal
    privado e abre o chat com `! Nome `.
- Testar em: jogador no mundo, nome no chat, membro da party e amigo.

## 4. Aviso de atualização (avaliar)

- Nível 1: consultar `https://api.github.com/repos/gmatiasfriske/pack-do-tio/releases/latest`
  ao abrir o jogo e mostrar no chat "Pack do Tio X.Y disponível: <link>".
- Nível 2: baixar o instalador automaticamente e avisar para executar com o jogo fechado.
- Nível 3: updater separado com verificação de SHA-256.
- Recomendação: começar pelo Nível 1 na 3.0.

## Ordem sugerida

1. Botão +10 (rápido, já tem base).
2. Mensagem privada no menu do botão direito (médio, reusa `BeginWhisper`).
3. Aviso de atualização (médio).
4. Modo 3D + câmera (grande, REA e muitos testes).
