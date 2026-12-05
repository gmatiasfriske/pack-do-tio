# Menu do botão direito — "Mensagem privada" (aprovado)

> Jogo: **v0.54** (também funciona na v0.53) · Estado: **testado e aprovado**.

## Objetivo

Adicionar a opção **"Mensagem privada"** no menu que abre com o botão direito
em um jogador/nome, chamando o `JadeClientUI.BeginWhisper(nome)`.

## Arquivos

- `src/ContextMenuModule.cs`
- `src/WhisperContactsModule.cs` (expõe `ObterUI()`)
- `src/ChatShortcutsModule.cs` (patch de `BeginWhisper`, já existente)

## Como funciona

### 1. `JadePlayerContextMenu.RefreshLabels` (Postfix)

O menu nativo tem 5 ações:
`Party`, `Trade`, `Inspect`, `Add friend`, `Duel`
(`actions` = 5 `Button`, `labels` = 5 `TMP_Text`, `names` = 5 strings).

No Postfix:
1. Lê o nome do alvo:
   - `chatPlayerName` (quando é um nome do chat), ou
   - `playerName.text` (o label "Clicked Player Name").
2. Acha a ação mais baixa do menu (`actions[i].transform.position.y`).
3. Clona a última ação como uma **6ª linha**:
   - nome do GameObject: `PackDoTioWhisperRow`
   - texto: **"Mensagem privada"**
   - `Button.interactable = true`
   - `CanvasGroup.interactable/blocksRaycasts = true`
   - cor do texto copiada do label do "Inspect" (cor normal)
4. Posiciona a linha **abaixo da última ação** (`ultima.position.y - rowHeight`).
5. Expande o painel (`RectTransform.sizeDelta.y = normalHeight + rowHeight`)
   para o fundo cobrir a nova linha.
6. No clique: `JadeClientUI.BeginWhisper(alvoAtual)` e `menu.Close()`.

### 2. Bolinha amarela (marca do mod)

- No canto **superior direito** da linha "Mensagem privada".
- `Image` 8×8 com um sprite de círculo gerado em runtime (textura 16×16).
- Cor amarela `(1, 0.9, 0.2)` e `raycastTarget = false`.
- Nome: `PackDoTioDot`.

### 3. `JadePlayerContextMenu.HandleInput` (Prefix)

- Se o mouse estiver em cima da linha do mod, o Prefix retorna `false`
  (não deixa o menu fechar/consumir o clique antes do `Button`).
- Sem isso, o clique podia fechar o menu sem executar a ação.

## Alvo e ação

- `BeginWhisper(nome)` já é patchado no 2.0: abre o chat com `! Nome `,
  força o canal privado e registra o contato na caixinha.
- Funciona para jogador no mundo, nome no chat, amigo e membro da party.

## Compatibilidade

- v0.53 e v0.54: o `JadePlayerContextMenu` e o `BeginWhisper` não mudaram.
- O menu é montado em runtime; não depende de offsets fixos.

## O que NÃO mexer

- Não alterar as 5 ações nativas.
- Manter a linha como clone da última ação (visual nativo).
- Manter a bolinha no canto superior direito (aprovado).
- Não remover o Prefix do `HandleInput` (é o que permite o clique).
