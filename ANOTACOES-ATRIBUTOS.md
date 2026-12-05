# Atributos +10 / -10 — implementado e aprovado

> Versão do jogo: **v0.53 / v0.54** · Estado: **testado e aprovado pelo usuário**.

## Arquivo

`src/AttributePlusTenModule.cs`
Patches registrados em `PackDoTioPlugin.cs`:
- `JadeCharacterPanels.InitializeAttributeActions` (Postfix)
- `JadeCharacterPanels.RefreshAttributeButtons` (Postfix)
- `JadeCharacterPanels.Tick` (Postfix)

## Como funciona

O jogo tem, para cada atributo (0–4):
- `spendButtons[i]` → botão **+1** (`Button`)
- `refundButtons[i]` → botão **-1** (`Button`)
- `StageAttributePoint(byte i)` → soma 1 ponto no rascunho
- `UndoAttributePoint(byte i)` → remove 1 ponto do rascunho
- `RefreshAttributeButtons()` → atualiza a UI
- `CanEditAttributes`, `DraftRemainingPoints`, `CanUndoAttributePoint(byte i)`

O mod **clona** os botões originais (não altera os +1/-1):
- clone do `+1` → texto **+10**, nome `PackDoTioPlus10_<i>`
- clone do `-1` → texto **-10**, nome `PackDoTioMinus10_<i>`

Ao clicar/segurar:
- **+10**: chama `StageAttributePoint(i)` até 10 vezes (para se os pontos acabarem).
- **-10**: chama `UndoAttributePoint(i)` até 10 vezes (para se não houver mais ponto no atributo).
- Depois chama `RefreshAttributeButtons()`.
- O `StageAttributePoint`/`UndoAttributePoint` já chamam `RefreshAttributePreview` internamente.

## Posição (aprovada)

- O +1 fica em `(12, -5)` e o -1 em `(12, -27)`, tamanho **16×16**.
- +10 em `(baseX - 2, -49)` e -10 em `(baseX - 2, -71)` (abaixo do -1).
- Largura dos clones: **20 px** (para o texto "+10"/"-10" não invadir o texto do atributo).
- Fonte: **10**.
- Pivot usado no cálculo: centro (os clones ficam alinhados à direita com o +1).

## Visibilidade

- **+10** aparece só quando `CanEditAttributes == true` e `DraftRemainingPoints > 0`.
- **-10** aparece só quando `CanEditAttributes == true` e `CanUndoAttributePoint(i) == true`.
- Quando os pontos acabam (ou não há ponto no atributo), o botão some (`SetActive(false)`).

## Segurar (hold)

- Detectado no `Tick` do `JadeCharacterPanels` (roda todo frame com o painel aberto).
- Usa `Mouse.current.leftButton.isPressed` + `Mouse.current.position.ReadValue()` e
  `RectTransformUtility.RectangleContainsScreenPoint(botão, mouse, null)`.
- Primeiro clique/segurar: aplica **na hora**.
- Depois de **0,40 s** segurando, repete a cada **0,05 s**.
- Soltar o mouse ou sair de cima do botão para a repetição.
- Se o botão sumir (acabaram os pontos), a repetição para.

## O que NÃO mexer

- Não alterar os botões +1/-1 originais.
- Não chamar `CmdCommitAttributes` (o servidor só recebe no **Confirmar**).
- Não usar `RefreshAttributePreview` sem argumento (a assinatura exige o estado).
- Manter a largura 20 e a fonte 10 (aprovado visualmente).
