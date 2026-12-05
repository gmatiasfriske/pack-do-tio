# Versões do instalador (arquivo)

Padrão de nome:

```
Pack_do_Tio_<versao_do_mod>-(Game-<versao_do_jogo>).exe
```

Exemplos:

| Arquivo | Mod | Jogo | Observação |
|---|---|---|---|
| `Pack_do_Tio_1.0-(Game-0.53).exe` | 1.0 | 0.53 | Primeira versão publicada. |
| `Pack_do_Tio_2.0-(Game-0.53).exe` | 2.0 | 0.53 | Chat novo: atalhos `!`/`@`/`$`, cursor no fim, persistência e caixinha de contatos. |

## Regras

- **Nunca apagar** as versões antigas: servem para testar atualização por cima e para reinstalar se a nova der problema.
- Sempre que sair uma versão nova do mod (ou o jogo atualizar), gerar um exe novo e salvar aqui.
- O nome deve mostrar **a versão do mod** e **a versão do jogo** que ela exige.
- A versão interna mostrada na janela do instalador (`Version: ...`) também deve ser atualizada.

## Teste de atualização

O instalador usa `shutil.copytree(..., dirs_exist_ok=True)`, então copia por
cima da instalação existente (BepInEx/dotnet/doorstop) sem apagar o que já
está lá. Teste recomendado:

1. Instalar a versão antiga (1.0) numa pasta de teste.
2. Rodar a versão nova (2.0) na mesma pasta.
3. Abrir o jogo e conferir o chat novo.
