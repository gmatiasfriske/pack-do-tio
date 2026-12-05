# Pack do Tio — Chat (documentação técnica)

> Versão do jogo: **Project Jade MMO v0.53 / v0.54**
> Estado: **APROVADO pelo usuário** (cursor, privado, grupo, global e caixinha de contatos).
> NÃO commitar/alterar o que funciona sem re-testar.

---

## 1. Arquivos

| Arquivo | Função |
|---|---|
| `src/ChatModule.cs` | Painel do chat: fundo sempre visível, scroll, bolinha de mensagem nova, foco e **cursor no fim ao abrir**. |
| `src/ChatShortcutsModule.cs` | Atalhos por símbolo (`!`, `@`, `$`, `#`), comandos nativos (`/w`, `/pm`, `/whisper`), canal no envio, `CloseChat`, `BeginWhisper` e remoção de contato inválido. |
| `src/WhisperContactsModule.cs` | Caixinha de contatos do privado (lista, scroll entre nomes, cores, posição). |
| `src/Il2CppNative.cs` | `Native.Offset/ReadInt/WriteInt/ReadRef` (offsets por nome de campo em runtime). |
| `src/PackDoTioPlugin.cs` | Registra cada patch individualmente com `try/catch` (`PatcherTentar*`). |

Todos os patches são individuais (nunca `PatchAll()`), cada um com seu próprio `try/catch`.

---

## 2. Canais do chat (v0.53 / v0.54)

Campo `JadeClientUI.chatChannel` no offset **0x3b0** (int).

| Valor | Canal | Símbolo visível no campo |
|---|---|---|
| `0` | Global (o "normal" por enquanto) | nenhum |
| `1` | Grupo (`= ` no jogo) | `@ ` |
| `2` | Privado (`/w Nome ` no jogo) | `! Nome ` |

O jogo do professor usa:
- `= mensagem` → grupo (canal 1)
- `@ mensagem` → global (canal 0)
- `/w Nome msg`, `/pm Nome msg`, `/whisper Nome msg` → privado (canal 2)

O mod **substitui** o `@` do professor por `@` = grupo. O global passa a ser `$` (ou nada).

---

## 3. Atalhos do mod

| Você digita | O mod traduz para o jogo | Canal | Fica no campo |
|---|---|---|---|
| `! Nome msg` | `/w Nome msg` | 2 (privado) | `! Nome ` |
| `@ msg` | `= msg` | 1 (grupo) | `@ ` |
| `$ msg` | `@ msg` | 0 (global) | nada |
| `# msg` | `@ msg` | 0 (global; guilda reservada) | nada |
| `/w Nome msg` | `! Nome msg` (intercepta) | 2 | `! Nome ` |
| `/pm Nome msg` | `! Nome msg` (intercepta) | 2 | `! Nome ` |
| `/whisper Nome msg` | `! Nome msg` (intercepta) | 2 | `! Nome ` |
| sem símbolo | mensagem direta | 0 (global) | nada |

A comparação dos comandos nativos é **case-insensitive** (`/W`, `/Pm`, `/WHISPER` funcionam).

---

## 4. Fluxo de digitação (`EditChat`)

Patch: `[HarmonyPatch(typeof(JadeClientUI), "EditChat")]` com **Prefix + Postfix**.

### Prefix
1. Se `enviando` for true, ignora a limpeza `EditChat("")` que o jogo faz após enviar.
2. Calcula `manter` (prefixo que deve continuar visível): `@ ` ou `! Nome `.
3. Guarda `ultimoSimbolo` (usado ao reabrir o chat).
4. Traduz:
   - `! ` → `/w `
   - `/w `, `/pm `, `/whisper ` → `! `
   - `@ ` → `= `
   - `$ ` / `# ` → `@ `
5. Se o texto não tem símbolo, marca `forcarGlobal = true`.

### Postfix
1. Se `forcarPrivado` (comando nativo) → escreve canal **2**.
2. Se `forcarGlobal` (apagou o símbolo) → escreve canal **0**.
3. Se o jogo converteu para global (`$`/`#`) → descobre e guarda o valor do canal global.
4. Recoloca o símbolo no campo se o jogo limpou (`@ ` no grupo; `! ` no privado).
5. Atualiza `ultimoCanal` (persistência).

> O `forcarGlobal`/`forcarPrivado` são aplicados no **Postfix**, porque o `EditChat` original roda depois do Prefix e sobrescreveria o canal.

---

## 5. Fluxo de envio (`SendChat`)

Patch: `[HarmonyPatch(typeof(JadeClientUI), "SendChat")]` **Prefix**.

1. Ignora mensagem vazia/só espaços (o jogo chama `SendChat` ao fechar o chat).
2. `enviando = true` (para o próximo `EditChat("")` ser ignorado).
3. Traduz **somente os símbolos do mod** (`TraduzirMod`):
   - `! ` → `/w `
   - `@ ` → `= `
   - `$ `/`# ` → `@ `
   - comandos nativos passam **direto** (não viram `!` no log).
4. Força o canal **antes** de enviar:
   - `@ ` → 1
   - `! ` ou comando nativo → 2
   - `$ `/`# `/sem símbolo → 0
5. Chama `WhisperContactsModule.RegistrarEnvio(nome)` para o privado (adiciona o contato).
6. Atualiza `ultimoCanal`/`ultimoSimbolo` (persistência).

---

## 6. Abrir o chat (`OpenChat`) — cursor e persistência

Patch: `ChatModule.Patch.CursorPatch` — **Prefix + Postfix**.

### Prefix
Restaura `ultimoCanal` em `0x3b0` **antes** do jogo criar o draft. Sem isso, o draft nasce global.

### Postfix
1. Lê o texto do `chatInput`.
2. `PrepararTextoAoAbrir(txt, canal)`:
   - Converte o draft do jogo para o formato do mod:
     - `/w Nome ` → `! Nome `
     - `/pm Nome `, `/whisper Nome ` → `! Nome `
     - `= ` → `@ `
     - `@ ` → `""` (global sem símbolo)
   - Se o campo estiver vazio:
     - canal 1 (grupo) → `@ `
     - canal 2 (privado) → `ultimoSimbolo` (`! Nome `)
3. Ativa o foco (`ActivateInputField`) e coloca o caret **no fim** (`caretPosition = novo.Length`, `MoveTextEnd(false)`).
4. `WhisperContactsModule.ChatAberto(true)` → a caixinha pode aparecer.

---

## 7. Fechar o chat (`CloseChat`)

Patch: **Prefix**.

- Salva o canal atual em `ultimoCanal` (antes do jogo resetar).
- `WhisperContactsModule.ChatAberto(false)` → esconde a caixinha.

---

## 8. PM pelo painel de amigos (`BeginWhisper`)

Patch: **Postfix** em `JadeClientUI.BeginWhisper(string nome)`.

Quando o jogador clica em **Whisper** no painel de amigos, o jogo preenche o draft direto, **sem passar pelo `EditChat`**. O patch:
1. `DefinirDestinatario(nome)` → `ultimoSimbolo = "! Nome "`, `ultimoCanal = 2`.
2. Força o canal **2**.
3. `WhisperContactsModule.RegistrarEnvio(nome)` → adiciona o contato.
4. Converte o draft (`/w Nome ` → `! Nome `) e coloca o caret no fim.

---

## 9. Caixinha de contatos (privado)

Arquivo: `src/WhisperContactsModule.cs`.
Renderizada no `LateUpdate` do `ChatModule` (`WhisperContactsModule.Tick`).

### Quando aparece
Somente quando **todas** as condições:
- Chat **aberto** (`ChatAberto(true)` via `OpenChat`).
- Canal **privado** (2).
- Lista com pelo menos 1 contato.

Some ao fechar o chat ou trocar para grupo/global.

### Layout (aprovado)
- Fica **abaixo do painel do chat**, alinhada à esquerda com o texto do chat.
- Fallback de posição (a tela é 1600×900):
  - `x = Screen.width * 0.006` (≈ 9,6 px)
  - `y = Screen.height * 0.095` (≈ 85,5 px, medido de baixo)
  - A lista cresce **para baixo** (pivot `(0,1)`).
- **5 nomes por coluna**; o 6º abre uma **nova coluna ao lado** (até 3 colunas / 15 nomes).
- Largura da coluna: **80 px**.
- Altura do item: **15 px** (dá o respiro na parte de baixo).
- Fonte: **11**.
- Cores:
  - selecionado: **amarelo** `(1, 0.92, 0.2)`
  - online: branco `(0.95, 0.95, 0.95)`
  - offline: cinza escuro `(0.55, 0.55, 0.55)`
- Fundo: preto translúcido `(0.03, 0.03, 0.03, 0.82)`.

### Scroll
- **Scroll do mouse troca o contato selecionado** (sem clique — clicar fora fecha o chat).
- Cooldown de **0,12 s** entre trocas.
- Scroll pra cima = contato anterior; pra baixo = próximo (dá a volta).
- O nome selecionado é aplicado no campo como `! Nome `, preservando a mensagem já digitada.
- `Input.mouseScrollDelta` via reflexão (o jogo usa o novo Input System; fallback para `UnityEngine.InputSystem.Mouse`).

### Validação / nomes
O `SimpleMove.FriendsView` foi localizado (`SimpleMove` via `JadeClientUI.hudPlayer`, `isLocalPlayer=True`), mas na v0.53 veio **vazio** (`rev=0`). Por isso a validação real é feita pelo **servidor**:

1. No envio (ou no Whisper do painel), o contato é adicionado **otimista** (`RegistrarEnvio`).
2. Se o servidor responder **"That player is offline or was not found."** ou **"That player is not online."**, o patch de `PlayerChat.AddSystemLog` chama `RemoverInvalido()` e remove o último contato pendente.
3. Se o nome estiver na lista de amigos (`FriendsView` ou painel), o status online/offline é atualizado quando o `FriendsRevision` muda.

Assim:
- Nome errado/offline **não fica** na lista.
- Quem estava online e ficou offline **permanece** na lista, em cinza escuro.
- A lista é **só em memória** — zera ao fechar o jogo.

### Seleção e campo
- `DefinirDestinatario(nome)` atualiza `ultimoSimbolo = "! Nome "` e `ultimoCanal = 2` no `ChatShortcutsModule`, para a persistência continuar certa.

---

## 10. Scroll do painel do chat

`ScrollRect.scrollSensitivity = 5.0f` (aplicado uma vez no `LateUpdate`).
Valor **maior = mais rápido**. Histórico: 2.0 → 3.0 → 3.5 → 4.5 → **5.0 (aprovado)**.

---

## 11. Fundo e legibilidade do chat

No `LateUpdate` (todo frame):
- `chatBackground` (Image @ 0x230): força `enabled = true`, `gameObject.SetActive(true)` e alpha mínimo **0.85**.
- `chatLog` (CanvasGroup @ 0x228): força `alpha >= 0.85`, `enabled = true`, `blocksRaycasts = true`.
- Motivo: o `CloseChat` do jogo chama `Behaviour::set_enabled(false)` no fundo; só mudar alpha não resolve.

---

## 12. Bolinha de mensagem nova

- Detecta mensagem nova por `PlayerChat.Version` (`chat` @ 0x3d8).
- Só acende se o usuário estiver rolado para cima (`normalizedPosition.y > 0.01`).
- Apaga quando chega nas recentes (`normalizedPosition.y <= 0.01`).
- Pisca em amarelo no canto do `chatBackground`.

---

## 13. O que NÃO mexer (aprovado)

- Cursor no fim ao abrir o chat.
- `/w`, `/pm`, `/whisper` → `! Nome ` (sem duplicar, sem poluir).
- `@ ` persiste no grupo ao reabrir.
- `$ `/sem símbolo vai pro global e o campo fica vazio.
- Caixinha abaixo do chat, alinhada, 5 por coluna, scroll entre nomes.
- Validação pelo servidor (remove nome inválido).
- Scroll do chat em 5.0.
- Fundo sempre visível.

---

## 14. Cuidados

- **Não usar `PatchAll()`** — cada patch é individual com `try/catch`.
- **Debug verboso** (`debug.txt` / `ChatDebug.txt`) grava arquivo a cada tecla e deixa o jogo lento. Usar só para diagnóstico e depois remover.
- **Não commitar** até o usuário testar e aprovar a versão final.
- Ao atualizar o jogo (nova versão), rodar a **REA** de novo: offsets mudam.
- O laboratório de teste é `G:\JADE\dev`. Não mexer no jogo oficial `G:\JADE\Project Jade\Game`.

---

## 15. Build / teste

```powershell
# compila e instala a DLL em G:\JADE\dev\BepInEx\plugins
& "G:\JADE\mods\pack-do-tio\build.ps1"

# abre o jogo dev para testar
Start-Process -FilePath "G:\JADE\dev\Project Jade MMO.exe" -WorkingDirectory "G:\JADE\dev"
```

- DLL gerada: `src/bin/Release/net6.0/PackDoTio.dll`
- Logs: `G:\JADE\dev\BepInEx\LogOutput.log` e `G:\JADE\mods\pack-do-tio\debug.txt`
- Debug do chat: `G:\JADE\mods\pack-do-tio\ChatDebug.txt`

---

## 16. Histórico resumido

1. Fundo do chat sempre visível e legível.
2. Scroll com o chat fechado + sensibilidade (chegou a 5.0).
3. Bolinha de mensagem nova.
4. Cursor no fim ao abrir (`/w Nome |` em vez de `|/w Nome`).
5. Atalhos `!`, `@`, `$`, `#`.
6. `@` do professor (global) substituído por grupo.
7. Persistência de canal/símbolo ao reabrir.
8. Comandos nativos viram `! Nome ` sem duplicar.
9. Caixinha de contatos com scroll, 5 por coluna e validação pelo servidor.
