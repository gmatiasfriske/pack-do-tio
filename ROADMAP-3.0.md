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

## 2. Botão +10 / -10 pontos de status — ✅ CONCLUÍDO E APROVADO

- Quando o jogador reseta os atributos, distribuir ponto a ponto é lento.
- Adicionados botões **+10** e **-10** em cada atributo, abaixo do botão de -1.
- Somam/removem 10 por clique e têm **hold** (segurar repete a cada 0,05s).
- Só aparecem quando há pontos para distribuir (+10) ou pontos no rascunho (-10).
- Implementação em `src/AttributePlusTenModule.cs`; detalhes em `ANOTACOES-ATRIBUTOS.md`.

## 3. "Mandar mensagem privada" no menu do botão direito — ✅ CONCLUÍDO E APROVADO

- Opção **"Mensagem privada"** adicionada como 6ª linha do `JadePlayerContextMenu`,
  abaixo de "Duel", com uma **bolinha amarela** no canto superior direito.
- Ao clicar, chama `JadeClientUI.BeginWhisper(nome)`: abre o chat com `! Nome `,
  força o canal privado e registra o contato.
- Funciona para jogador no mundo, nome no chat, amigo e membro da party.
- Implementação em `src/ContextMenuModule.cs`; detalhes em `ANOTACOES-MENU.md`.

## 4. Aviso de atualização (avaliar)

- Nível 1: consultar `https://api.github.com/repos/gmatiasfriske/pack-do-tio/releases/latest`
  ao abrir o jogo e mostrar no chat "Pack do Tio X.Y disponível: <link>".
- Nível 2: baixar o instalador automaticamente e avisar para executar com o jogo fechado.
- Nível 3: updater separado com verificação de SHA-256.
- Recomendação: começar pelo Nível 1 na 3.0.

## Ordem sugerida

1. ✅ Botão +10 / -10 (concluído e aprovado).
2. ✅ Mensagem privada no menu do botão direito (concluído e aprovado).
3. Aviso de atualização (médio) — **próxima fase**.
4. Modo 3D + câmera (grande, REA e muitos testes).

> Compatibilidade atual: **Project Jade MMO v0.54** (funciona também na v0.53).
> REA da v0.54 confirmou `visibleHalfSize=0x38` e `mapCamera=0x30`.
