# Como reconstruir o Instalador Pack do Tio

> O `instalador.py` original foi apagado depois do build. O código foi
> **recuperado do `.pkg` do PyInstaller** e está em
> `instalador_recuperado.pyc` (marshal, Python 3.11).

## Arquivos

| Arquivo | Função |
|---|---|
| `instalador_recuperado.pyc` | Código original recuperado (marshal, sem header). |
| `build-novo\instalador_code.pyc` | Cópia do código usada pelo launcher. |
| `build-novo\launcher.py` | Executa o código recuperado dentro do PyInstaller. |
| `payload\` | BepInEx + dotnet + doorstop + `PackDoTio.dll`. |
| `musicas\` | Música de fundo do instalador. |
| `Pack_do_Tio_2.0-(Game-0.53).exe` | Executável final (onefile, ~78 MB). |
| `versões\` | Arquivo de todas as versões publicadas (nunca apagar). |

## Requisitos

- Python **3.11.9**
- PyInstaller **6.22.3**
- pygame **2.6.1**
- tkinter (vem com o Python do Windows)

## Atualizar a DLL do mod

```powershell
Copy-Item "G:\JADE\mods\pack-do-tio\src\bin\Release\net6.0\PackDoTio.dll" `
  "G:\JADE\release\pack-do-tio\payload\BepInEx\plugins\PackDoTio.dll" -Force
```

## Atualizar a versão mostrada na janela

A versão do mod fica na constante `"Version: 1.0.0"` do código recuperado.
Para gerar a **2.0**, rode uma vez (Python 3.11):

```python
import marshal, types

src = r"G:\JADE\release\pack-do-tio\instalador_recuperado.pyc"
dst = r"G:\JADE\release\pack-do-tio\build-novo\instalador_code.pyc"
old, new = "Version: 1.0.0", "Version: 2.0"

def repl(c):
    consts, changed = [], False
    for k in c.co_consts:
        if isinstance(k, types.CodeType):
            nk, ch = repl(k)
            changed = changed or ch
            consts.append(nk)
        elif isinstance(k, str) and k == old:
            consts.append(new)
            changed = True
        else:
            consts.append(k)
    return (c.replace(co_consts=tuple(consts)), True) if changed else (c, False)

code = marshal.loads(open(src, "rb").read())
new_code, _ = repl(code)
open(dst, "wb").write(marshal.dumps(new_code))
```

> A `VERSAO_JOGO` (`0.53`) **não** muda: é a versão do jogo que o mod exige.

## Rebuild

```powershell
Set-Location "G:\JADE\release\pack-do-tio\build-novo"

pyinstaller --noconfirm --onefile --windowed `
  --name "Pack_do_Tio_2.0-(Game-0.53)" `
  --add-data "G:\JADE\release\pack-do-tio\payload;payload" `
  --add-data "G:\JADE\release\pack-do-tio\musicas;musicas" `
  --add-data "G:\JADE\release\pack-do-tio\build-novo\instalador_code.pyc;." `
  --hidden-import pygame `
  --hidden-import tkinter `
  --hidden-import tkinter.filedialog `
  --hidden-import tkinter.ttk `
  launcher.py
```

O exe sai em `build-novo\dist\Pack_do_Tio_2.0-(Game-0.53).exe`.

Depois:

```powershell
$exe = "G:\JADE\release\pack-do-tio\build-novo\dist\Pack_do_Tio_2.0-(Game-0.53).exe"
Copy-Item $exe "G:\JADE\release\pack-do-tio\Pack_do_Tio_2.0-(Game-0.53).exe" -Force
Copy-Item $exe "G:\JADE\release\pack-do-tio\versões\Pack_do_Tio_2.0-(Game-0.53).exe" -Force
```

## Por que o launcher?

O PyInstaller não aceita `.pyc` como script principal e não enxerga os
imports que estão dentro do código recuperado (`tkinter`, `pygame`). O
`launcher.py` carrega o marshal, executa com `__name__ == "__main__"` e o
PyInstaller inclui as dependências via `--hidden-import`.

O código original já usa `base_dir()` com `sys._MEIPASS`, então o payload
e a música são encontrados dentro do onefile.

## Teste

1. Abra o exe.
2. Escolha a pasta do jogo (AUTO ou manual).
3. INSTALL → deve aparecer `INSTALLED WITH SUCCESS!`.
4. Abra o jogo e teste o chat novo.

> O instalador não busca sozinho na abertura; a busca só acontece ao
> clicar em AUTO. Ele ignora a Lixeira.
