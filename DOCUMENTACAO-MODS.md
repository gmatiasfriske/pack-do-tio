# Pack do Tio — Documentação de Desenvolvimento

Registro de erros, soluções e descobertas. Serve de base para criar novos mods.
Última atualização: v0.53 do jogo. Pack publicado no GitHub (gmatiasfriske/pack-do-tio).

---

## 1. Arquitetura do carregador (BepInEx 6 IL2CPP)

O jogo usa Unity 6 (IL2CPP metadata v39). O carregador é **BepInEx 6 build 793** (NÃO o IL2CPP nativo).

### Arquivos essenciais do BepInEx (ficam na raiz do jogo)
- `BepInEx/` (core + plugins)
- `dotnet/` (contém `coreclr.dll` — runtime .NET que o BepInEx IL2CPP precisa)
- `doorstop_config.ini` (configura o carregamento; aponta para `BepInEx\core\BepInEx.Unity.IL2CPP.dll`)
- `version.dll` (proxy do Doorstop que intercepta a inicialização do jogo)
- `winhttp.dll` (proxy alternativo do Doorstop)
- `.doorstop_version` (arquivo que ATIVA o doorstop; conteúdo `2`)

> ⚠️ **ERRO GRAVE #1:** Ao recriar a pasta dev copiando só os arquivos do jogo (exe, dlls, `_Data`), os arquivos do BepInEx acima se PERDEM. Sem eles o BepInEx NÃO injeta, nenhum patch roda, e parece que "só o zoom nativo funciona".
>
> **Solução:** NUNCA recriar a pasta dev do zero. Ao atualizar o jogo, copiar SÓ os arquivos do jogo por cima, mantendo `BepInEx/`, `dotnet/`, `doorstop_config.ini`, `version.dll`, `winhttp.dll`, `.doorstop_version`.
>
> **Como diagnosticar:** se o `output_log.txt` (com `redirect_output_log = true`) NÃO tiver o banner do BepInEx no topo, o BepInEx não injetou — é problema de arquivo do doorstop, não do mod.

---

## 2. REA (Reverse Engineering Assembly) por versão

Cada versão do jogo tem `GameAssembly.dll` diferente. Rodar o script após cada atualização:

```
python "G:\JADE\mods\minimap-zoom\reanalisar.py" "<caminho>\GameAssembly.dll" "<caminho>\Project Jade MMO_Data\il2cpp_data\Metadata\global-metadata.dat"
```

Gera `mod-map.json` com offsets. Exemplo v0.51:
- `visibleHalfSize_offset`: 0x38
- `mapCamera_offset`: 0x30
- `owner_offset`: 0x70
- `JadeMapPanel::LateUpdate`: 0x180528dc0 (endereço da função, muda por versão)

> ⚠️ **ERRO GRAVE #2:** Fazer `[HarmonyPatch]` para um método que NÃO existe na classe faz o `h.PatchAll()` lançar exceção e **cancelar TODOS os patches** — inclusive os bons. Resultado: nada funciona e parece que só o zoom nativo aparece.
>
> **Solução:** PATCHAR CADA MÉTODO INDIVIDUALMENTE com try/catch próprio (ver `PackDoTioPlugin.PatcherTentar`). Assim um patch ruim não derruba os outros.

---

## 3. Métodos que o jogo REALMENTE chama (v0.51)

Descoberta crítica via patch de diagnóstico em cada método candidato:

| Classe | Método | Existe no metadata | O jogo CHAMA? |
|--------|--------|--------------------|---------------|
| JadeMapPanel | Awake | SIM | SIM (1x ao criar) |
| JadeMapPanel | BeforeRender | SIM | **SIM (todo frame)** |
| JadeMapPanel | AfterRender | SIM | SIM (todo frame) |
| JadeMapPanel | Update | SIM | **NÃO** |
| JadeMapPanel | Tick | SIM | **NÃO** |
| JadeMapPanel | LateUpdate | NÃO | — |
| SimpleMove | Start | SIM | SIM (ao entrar no mundo) |
| SimpleMove | Update | NÃO | — |

> ⚠️ **ERRO GRAVE #3:** A lógica estava em `JadeMapPanel.Update`, que EXISTE mas o jogo NUNCA CHAMA. Por isso coordenadas/zoom não rodavam.
>
> **Solução:** Rodar a lógica por frame em **BeforeRender**. Inicialização em **Awake**. Entrada no mundo em **SimpleMove.Start**.

**Regra geral:** sempre confirmar com patch de diagnóstico qual método o jogo chama, não assumir que `Update` roda.

---

## 4. Sistema de arquivos a partir do Load() NÃO funciona

`System.IO.File.AppendAllText` no `Load()` do plugin BepInEx IL2CPP falha silenciosamente (contexto sem acesso a disco).

**Solução:** usar `FileStream` com `Flush()` explícito DENTRO dos patches (thread do Unity), onde o IO funciona. Para logs, usar `log.LogInfo` + `UnityEngine.Debug.Log`.

---

## 5. Logs do BepInEx são bufferizados

`BepInEx/LogOutput.log` só é gravado no **fechamento limpo** do jogo. Forçar kill do processo impede o flush.

**Solução:** fechar o jogo normalmente (`CloseMainWindow`) antes de ler o log, OU usar `redirect_output_log = true` no `doorstop_config.ini` (grava em `output_log.txt` em tempo real), OU escrever debug em arquivo via FileStream nos patches.

---

## 6. Modulo do Minimapa — estado atual (funcionando)

- **Zoom**: scroll do mouse sobre o minimapa, passo 5, 15–100, salvo em `zoom.txt`.
- **Coordenadas X/Y**: abaixo do minimapa, lidas de `Camera.main.transform.position` (segue o jogador local), com fallback SimpleMove não-nulo.
- **Centro 0,0**: configurável em `config.json` (`coords.origin_x`, `coords.origin_z`).
- **Rotação 45°**: o mapa é girado 45°, então andar num eixo muda os dois. Aplicar rotação inversa configurável (`coords.rotation_degrees`) para alinhar aos eixos da tela.
- **Visibilidade**: só quando `IsOpen` (mapa aberto) E jogador no mundo.
- **Roda em**: `JadeMapPanel.BeforeRender`.

### TODO pendente
- [x] Bloquinhos de direção menores (26x15), pretos (cor da borda), texto branco tamanho 10.
- [x] Corrigir movimento das setas: marcadores PARENTADOS ao RawImage do mapa (seguem sozinhos).
- [x] Coordenada congelando: texto atualiza sempre que muda.
- [x] Trocar rótulos para N/S/O/L (cardeais).
- [x] Des-rotacionar 45°: `coords.rotation_degrees` no config, aplicado em ObterPosicao.

### Des-rotacionação 45° (eixos alinhados à tela)
O mapa é girado 45°, então andar num eixo muda os dois. Solução: aplicar rotação inversa ao vetor (dx,dz) antes de exibir:
```
rad = rotationDeg * PI/180
rx = dx*cos(rad) + dz*sin(rad)
rz = -dx*sin(rad) + dz*cos(rad)
```
`rotation_degrees` configurável (45, -45, 135...) para calibrar o sentido. Assim andar "pra cima" muda só um eixo exibido.

### Descoberta: posição do jogador
`SimpleMove.transform.position` (do SimpleMove ativo na cena) JÁ dá a posição real do mapa (ex.: 12309, 8225). O que parecia "floating origin / valores malucos" era só o jogador NÃO estar totalmente carregado no mundo durante o teste (o `FindObjectsOfTypeAll` pegava um template em 0,0,0). Não é floating origin — é só esperar o jogador entrar 100% no mundo.

### Descoberta: SimpleMove template vs jogador real (SOLUÇÃO FINAL)
Existe um `SimpleMove` template em (0,0,0) E vários outros jogadores/NPCs (SimpleMove) com pos != 0. Filtrar por "posição não-nula" NÃO resolve — pegava outros players que andavam perto. **Solução final:** usar `UnityEngine.Camera.main.transform.position` (x/z) — a câmera principal SEMPRE segue o jogador local, nunca outros. Fallback: SimpleMove não-nulo.

### Calibração do centro (0,0)
`config.json` → `coords.origin_x` / `origin_z`. Se no centro real aparece `X: -20 Y: -19`, subtrair esses valores da origem (origin_x -= 20, origin_z -= 19) para o centro virar 0,0. Config lido só no Init — reiniciar o jogo após editar.

### Dois modos de coordenada (config) — botão removido
O professor colocou o mapa girado 45°, então andar num eixo muda os DOIS eixos. Modo único atual:
- **Modo CORRIGIDO (alinhado à tela):** `rotation_degrees = 45`. Rotação inversa; andar muda só UM eixo. Pontos cardeais no MEIO dos lados.
- (O botão de alternar modo e o modo original 0° foram REMOVIDOS a pedido do usuário — fica só o corrigido.)
- `invert_x` / `invert_y` (bool): invertem o sinal de cada eixo exibido (ex.: Y que aumenta indo pra direita → `invert_y = true`).
- `rotation_degrees` lido de `config.json` → `coords`. Reiniciar após editar.

### Abertura automática do mapa (REA do get_IsOpen/Toggle)
`IsOpen` é propriedade SOMENTE-GETTER (`get_IsOpen` @ 0x18052a9a0): lê o GameObject `panel` (offset 0x20) e retorna o active dele. `Toggle` (@0x180529be0) só funciona quando o campo `available` (offset **0x88**) != 0. Solução: no BeforeRender, checar `available` (0x88) e chamar `Toggle` quando != 0, até IsOpen virar true. (Há também `ApplyWheelZoom` @0x180528120 = zoom nativo, e `Close` @0x180528a20.)

### Pontos cardeais (N/S/O/L)
Marcadores parentados ao RawImage do mapa, no MEIO de cada lado (não nos cantos):
- N (Norte) = topo-centro, S (Sul) = baixo-centro, O (Oeste) = esquerda-centro, L (Leste) = direita-centro.
- Fonte 18, texto branco, fundo preto 10% opacidade (sombrinha leve).
- % do zoom: texto branco com fundo preto 50% no canto inferior direito do mapa.

### Limite de zoom 100% do jogo
O jogo TRAVA o zoom em 100% (orthographicSize/visibleHalfSize). Acima disso (ex.: 115%), o jogo força 100% por um frame e depois vai pro valor → PISCADA. Solução: limitar MAX=100 (faixa 0–100 fica perfeita). `zoom.txt` é clampado pra [MIN,MAX] no load.

### Descoberta: BeforeRender só dispara com mapa aberto
`JadeMapPanel.BeforeRender` só é chamado quando o mapa está sendo renderizado (aberto). Com o mapa fechado, o contador de frames congela e a coordenada para de atualizar. Isso explica o "congelamento" de alguns segundos. Aceitável, pois a coordenada só aparece com mapa aberto mesmo.

### Descoberta: tamanho do minimapa e CanvasScaler
`rect.width * lossyScale` dava valor errado quando há CanvasScaler (setas voavam pra fora). `GetWorldCorners` retorna os cantos em pixels de tela reais — confiável. Usar isso para posicionar elementos relativos ao mapa.

### ⚠️ ARMADILHA CRÍTICA DO BUILD (perdeu MUITO tempo)
O `dotnet build` incremental às vezes NÃO recompila mesmo com o fonte mudado, e se o build FALHA (ex.: enum inexistente como `TextAlignmentOptions.LowerRight` — o certo é `BottomRight`), a DLL velha permanece em `bin/Release`. O `build.ps1` antigo copiava essa DLL velha achando que era nova, e o jogo carregava código antigo — parecia que "nada mudava".
**Solução (já no build.ps1):**
1. Apagar a DLL de `bin/Release` ANTES de compilar.
2. Verificar `$LASTEXITCODE -eq 0` E `Test-Path $dll` antes de copiar.
3. Se falhar, NÃO copiar nada (e avisar "FALHA NA COMPILACAO").
**Como confirmar que o código novo está na DLL:** ler os bytes da DLL e buscar uma string única em UTF-16 (strings .NET são UTF-16, não ASCII):
```powershell
$bytes=[IO.File]::ReadAllBytes("...PackDoTio.dll")
$uni=[Text.Encoding]::Unicode.GetString($bytes)
if($uni -match 'PackZoomText'){"codigo novo OK"}
```

---

## 7. Checklist para criar um novo mod


---

## MODULO CHAT (acessibilidade) - IMPLEMENTADO E APROVADO (v0.53) ✅

Arquivos:
- `src/ChatModule.cs` — painel/fundo/scroll/bolinha/cursor.
- `src/ChatShortcutsModule.cs` — atalhos por símbolo, comandos nativos, canais, `BeginWhisper`, remoção de contato inválido.
- `src/WhisperContactsModule.cs` — caixinha de contatos do privado.

Registro no `PackDoTioPlugin.cs` com `PatcherTentar*` (individual, com `try/catch`, nunca `PatchAll`).

### Classes REA (v0.53)
- **JadeClientUI** (type 6025, 100 metodos) - controla o PAINEL do chat.
  - Campos (offsets descobertos em runtime via `Native.Offset`):
    - `chatScroll` = **0x240 (576)** → UnityEngine.UI.ScrollRect
    - `chatBackground` = **0x230 (560)** → UnityEngine.UI.Image
    - `chatLog` = **0x228 (552)** → CanvasGroup
    - `chatInput` → TMPro.TMP_InputField
    - `chatChannel` = **0x3b0 (944)** → int (0=global, 1=grupo, 2=privado)
    - `chat` = PlayerChat (versão das mensagens)
  - Metodos: `UpdateChat(bool)`, `Update`, `LateUpdate`, `OpenChat`, `CloseChat`, `DismissChatOutside`, `EditChat`, `SendChat`, `BeginWhisper`, `HandleChatEnter`, `OnChatInputUpdated`.
- **PlayerChat** (type 6161) - logica do BALAO + histórico.
  - `AddSystemLog(string, int)` → recebe avisos do servidor ("offline or was not found").
  - Propriedade `Version` (long) usada para detectar mensagens novas.
- **SimpleMove** (NetworkBehaviour do jogador local)
  - `FriendsView` (array de `FriendView` com `name`/`online`) + `FriendsRevision`.
  - Na v0.53 o `FriendsView` veio **vazio** (`rev=0`); por isso a validação real é pelo servidor.

### Canais (confirmado por REA/debug)
| Canal | Valor | Simbolo do mod | Comando do jogo |
|---|---|---|---|
| Global | 0 | nenhum / `$` / `#` | `@ ` |
| Grupo | 1 | `@ ` | `= ` |
| Privado | 2 | `! Nome ` | `/w Nome `, `/pm`, `/whisper` |

### Atalhos (aprovados)
- `! Nome msg` → `/w Nome msg` (privado)
- `@ msg` → `= msg` (grupo) — **substitui** o `@` do professor, que era global
- `$ msg` → `@ msg` (global)
- `# msg` → `@ msg` (global; guilda reservada)
- `/w`, `/pm`, `/whisper` (case-insensitive) → `! Nome ` (privado)
- sem símbolo → global

### Descobertas importantes (erros corrigidos)
1. **O fundo NAO some por alpha** — o `CloseChat` chama `UnityEngine.Behaviour::set_enabled(false)` (0x1821ce2a0) no `chatBackground` (Image @ 0x230). Mudar `color.a` NAO adianta se o Image estiver `enabled=false`. **Solucao:** no LateUpdate, forcar `img.enabled = true` + `go.SetActive(true)`.
2. **`UpdateChat` so roda com chat aberto** — por isso o patch tem que ser no **`LateUpdate`** (roda todo frame, mesmo com chat fechado). O `LateUpdate` eh a "ultima palavra do frame".
3. **ScrollRect.scrollSensitivity**: valor **maior = mais rapido**. Histórico: 0.5 lento, 1.2 melhor, 2.0 ideal na época, depois **5.0 (aprovado no final)**.
4. **Indicador de mensagem nova**: bolinha amarela piscando no canto do chatBackground. Só acende quando: (a) `chat.Version` mudou E (b) `scrollRect.normalizedPosition.y > 0.01` (usuario rolado pra cima). Apaga quando chega no fim.
5. **chatLog (CanvasGroup)**: forcar `alpha >= 0.85`, `enabled=true`, `blocksRaycasts=true`.
6. **`Native.Offset(type, "campo")`** usa `il2cpp_class_get_field_from_name + il2cpp_field_get_offset` em runtime.

### Cursor e persistência (aprovado)
- `ChatModule.CursorPatch` em `OpenChat` (Prefix + Postfix):
  - Prefix restaura `ultimoCanal` em `0x3b0` **antes** do jogo criar o draft.
  - Postfix converte o draft (`/w Nome ` → `! Nome `, `= ` → `@ `, `@ ` → vazio), coloca `@ `/`! Nome ` se o campo estiver vazio e põe o caret **no fim**.
- `EditChat` Prefix/Postfix traduz e força o canal (grupo/privado/global).
- `SendChat` Prefix traduz só os símbolos do mod, força o canal e registra o contato.
- `CloseChat` Prefix salva o canal e esconde a caixinha.
- `BeginWhisper` Postfix cobre o botão "Whisper" do painel de amigos (que não passa pelo `EditChat`).

### Caixinha de contatos (aprovada)
- Aparece **abaixo do painel do chat**, alinhada à esquerda, só com o chat aberto e no canal privado.
- **Scroll do mouse troca o contato** (o clique fecha o chat, por isso não usamos clique).
- 5 nomes por coluna; o 6º abre coluna ao lado (até 3 colunas / 15 nomes).
- Coluna 80px, item 15px, fonte 11.
- Selecionado amarelo; online branco; offline cinza escuro.
- Lista só em memória (zera ao fechar o jogo).
- Validação: adiciona no envio e remove quando o servidor responde "offline or was not found"/"is not online" (`PlayerChat.AddSystemLog`). Quem fica offline depois permanece em cinza.

### Pedidos do usuario atendidos
1. ✅ Chat/fundo sempre visivel (nao some em 5s nem ao fechar).
2. ✅ Fundo legivel com o chat fechado.
3. ✅ Scroll funciona com chat fechado + sensibilidade **5.0**.
4. ✅ Indicador visual (bolinha amarela piscando) de mensagem nova quando rolado pra cima.
5. ✅ Cursor no fim ao abrir (`/w Nome |`).
6. ✅ Atalhos `!`, `@`, `$`, `#` + comandos nativos.
7. ✅ Grupo `@` persiste; global sem símbolo; privado `! Nome ` persiste.
8. ✅ Caixinha de contatos com scroll e validação.

> PENDENTE (nao pedido mais, mas anotado): aumentar a quantidade de mensagens visiveis (tamanho do chatLog / HistoryCapacity do PlayerChat). Usuario said que ficou bom com o atual.

---

## CONSOLE DO BEPINEX (primeira execucao) - IMPLEMENTADO

Arquivo: `src/MinimapZoomModule.cs` (`AjustarConsole` + `EsconderConsole`).

- O `BepInEx.cfg` do payload vem com `[Logging.Console] Enabled = true` para a **primeira** execucao mostrar o progresso do Il2CppInterop.
- No primeiro boot, o mod cria o marcador `BepInEx\config\packdo-tio-init.txt` e deixa o console visivel.
- Quando o mundo carrega (`JadeMapPanel.Awake`), o mod **esconde o console** via Win32 (`GetConsoleWindow` + `ShowWindow(SW_HIDE)`) e grava `Enabled = false` no `BepInEx.cfg`.
- Nos boots seguintes o console nao abre. Se o instalador copiar `Enabled = true` por cima numa atualizacao, o mod forca `false` e esconde o console imediatamente no `Load` (fallback).
- O jogo nao e fechado; so a janela do console e escondida. O log continua em `BepInEx\LogOutput.log`.

---

## COMPATIBILIDADE v0.54 — VERIFICADO

- REA rodada na v0.54 (`GameAssembly.dll` SHA `5b3bc1e8...`).
- `JadeMapPanel.visibleHalfSize` = **0x38** (inalterado) e `mapCamera` = **0x30** (inalterado).
- `cameraHeight` = 0x3c, `owner` = 0x70, `nextRender` = 0x7c (inalterados).
- O mod agora resolve **todos** os campos por `Native.Offset` em runtime
  (inclusive `chatChannel`, `mapCamera` e `available`), sem offset fixo.
- BepInEx regenerou o interop da v0.54; o mod foi recompilado contra ele.
- Chat, minimapa, atributos e menu do botão direito testados na v0.54.

---

## ATRIBUTOS +10 / -10 — IMPLEMENTADO

Arquivo: `src/AttributePlusTenModule.cs`.

- Clona os botões nativos +1/-1 e cria **+10** e **-10** abaixo do botão de menos.
- Só aparecem quando `CanEditAttributes` e há pontos (`+10`) ou ponto no rascunho (`-10`).
- Clique soma/remove 10; **segurar** repete a cada 0,05s (detectado no `Tick` do painel).
- Chama `StageAttributePoint`/`UndoAttributePoint` e `RefreshAttributeButtons`.
- Não confirma nada no servidor (só no Confirmar nativo).
- Detalhes em `ANOTACOES-ATRIBUTOS.md`.

---

## MENU DO BOTÃO DIREITO — "MENSAGEM PRIVADA" — IMPLEMENTADO

Arquivo: `src/ContextMenuModule.cs`.

- Adiciona uma 6ª linha **"Mensagem privada"** no `JadePlayerContextMenu`,
  abaixo de "Duel", com bolinha amarela no canto superior direito (marca do mod).
- Clona a última ação nativa, força `interactable`/CanvasGroup/cor normal,
  posiciona abaixo e expande o painel (`normalHeight + rowHeight`).
- Ao clicar: `JadeClientUI.BeginWhisper(nome)` + `menu.Close()`.
- O `BeginWhisper` (já patchado) abre o chat com `! Nome ` e registra o contato.
- `HandleInput` prefix deixa o clique passar para a linha do mod.
- Funciona em jogador no mundo, nome no chat, amigo e party.
- Detalhes em `ANOTACOES-MENU.md`.
