# Prestigio Host Mod

Pacote de mods de Among Us com um menu para o host ligar e desligar cada mod.

## O que tem aqui
- `MenuMods/`  → o código do menu (botão "Mods" do host)
- `MODS_DOS_AMIGOS/`  → DLLs prontas de amigos (por enquanto: Primeiro a Votar Morre, do Chavinho)
- `.github/workflows/build.yml`  → faz o GitHub compilar tudo sozinho

## Como compilar (igual aos outros mods)
1. Suba tudo para um repositório no GitHub (inclusive a pasta escondida `.github`).
2. Aba **Actions** → rode "Compilar Prestigio Host Mod" → baixe o arquivo **PrestigioHostMod**.

O projeto usa sempre as bibliotecas mais novas do Among Us (versão da Steam). Se algum dia o jogo
atualizar e o mod parar de funcionar, é só rodar o Actions de novo.

## Como instalar (jogo com BepInEx já instalado)
Copie a pasta `PrestigioHostMod` (que está dentro de `BepInEx/plugins/` do pacote) para a pasta `BepInEx/plugins/` do seu Among Us.
Ela fica assim:
```
BepInEx/plugins/PrestigioHostMod/
  PrestigioHostMod.dll
  Mods/
    PrimeiroAVotarMorre.dll
```
O BepInEx procura DLLs em todas as subpastas, então cada mod novo é só jogar a DLL em `Mods/`.

## Como usar
Crie uma sala como host. No lobby aparece o botão **Mods** no canto de cima. Clique, ligue o mod e jogue.
Os mods começam DESLIGADOS; as escolhas ficam salvas.

## Adicionar um mod novo de amigo (só tem a DLL)
1. Coloque a DLL em `MODS_DOS_AMIGOS/`.
2. Me mande a DLL: eu descubro qual é o "interruptor" dele e te passo o bloco `Registrar(...)` para colar em `ModManager.cs`.
