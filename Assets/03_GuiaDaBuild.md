# Guia da Build — gerar o jogo para outra pessoa baixar e jogar

Este guia gera uma pasta com o jogo para **Windows** (um `.exe` + arquivos), que você compacta em `.zip`
e manda para alguém. A pessoa só descompacta e clica duas vezes no `.exe`. Não precisa ter Unity.

## Sumário
1. [Antes de gerar](#1-antes-de-gerar)
2. [Cenas da build](#2-cenas-da-build)
3. [Configurações do Player (nome, ícone, tela)](#3-configurações-do-player-nome-ícone-tela)
4. [Gerar a build](#4-gerar-a-build)
5. [Testar](#5-testar)
6. [Compartilhar](#6-compartilhar)
7. [O que a outra pessoa faz](#7-o-que-a-outra-pessoa-faz)
8. [Problemas comuns](#8-problemas-comuns)

---

## 1. Antes de gerar
- **Saia do Play** e salve todas as cenas (**Ctrl+S** em cada uma).
- Na Caatinga, deixe a iluminação que deve ser o **padrão** (objeto `Iluminacao` → botão **Noite**, **Tarde** ou **Manhã**).
  O jogador ainda pode trocar em **Configurações → Imagem → Iluminação**.
- Refaça o **Bake do NavMesh** se mexeu no cenário (objeto `NavMesh` e `Arena_Galpao` → **Bake**). Sem isso, os inimigos ficam parados.
- Console sem erros vermelhos (**Clear** e dê um Play rápido para conferir).

## 2. Cenas da build
**File → Build Profiles** → **Scene List**. Tem que estar assim (marcadas, nessa ordem):

| Índice | Cena | Por quê |
|---|---|---|
| 0 | `Assets/Scenes/MenuPrincipal` | é a primeira que abre quando o jogo inicia |
| 1 | `Assets/_Project/Scenes/Caatinga` | a fase (o botão **Jogar** abre ela) |

Se faltar alguma, arraste do **Project** para a lista. Se a ordem estiver errada, arraste para cima/baixo.

## 3. Configurações do Player (nome, ícone, tela)
Ainda em **Build Profiles**, escolha **Windows** na lista da esquerda. Se não for a plataforma ativa, clique em **Switch Platform**
(demora um pouco na primeira vez). Depois clique em **Player Settings…** (ou **Edit → Project Settings → Player**):

| Campo | O que colocar |
|---|---|
| **Company Name** | o nome do grupo (hoje está `DefaultCompany`) |
| **Product Name** | `BackCountry Bullet` (é o nome da janela e do `.exe`) |
| **Version** | ex.: `0.1.0` (aumente a cada build que mandar) |
| **Default Icon** | uma imagem quadrada (ex.: 512×512) — opcional |
| **Resolution and Presentation → Fullscreen Mode** | **Fullscreen Window** (já está) |
| **Other Settings → Scripting Backend** | **Mono** (gera rápido e não precisa instalar nada a mais) |

> **IL2CPP** deixa o jogo um pouco mais rápido, mas precisa do Visual Studio com "Desenvolvimento para desktop com C++" instalado
> e a build demora bem mais. Para mandar para os amigos, **Mono** está ótimo.

**Edit → Project Settings → Quality**: na linha **Windows**, a qualidade padrão (o "✓" verde) deve ser **PC**.

## 4. Gerar a build
1. **File → Build Profiles** → **Windows**.
2. **Development Build**: **desmarcado** (marcado deixa o jogo mais lento e mostra textos de depuração).
3. Clique em **Build**.
4. Escolha uma pasta **vazia, fora da pasta Assets**, por exemplo
   `BackCountry_Bullet/Builds/BackCountryBullet_0.1.0` (crie a pasta `Builds` — ela já é ignorada pelo Git,
   então a build não vai parar no repositório).
5. Espere terminar (a primeira vez demora vários minutos: o Unity compila os shaders). No fim, a pasta abre sozinha.

O que aparece na pasta:
```
BackCountry Bullet.exe                          ← o jogo
BackCountry Bullet_Data/                        ← cenas, modelos, texturas (obrigatório)
UnityPlayer.dll, UnityCrashHandler64.exe ...    ← obrigatórios
MonoBleedingEdge/                               ← obrigatório (Mono)
BackCountry Bullet_BurstDebugInformation_DoNotShip/   ← NÃO mande (só serve para depurar)
```

## 5. Testar
Antes de mandar, abra o `.exe` você mesmo e confira: menu → **Jogar** → a fase carrega; **Esc** pausa;
**Configurações → Imagem** troca a iluminação; morrer e **Tentar de novo**; entrar na torre (**E**) e a luta com o boss.

## 6. Compartilhar
1. **Apague** (ou deixe de fora) a pasta `..._BurstDebugInformation_DoNotShip`.
2. Selecione o resto, **botão direito → Compactar para arquivo ZIP** (Windows 11: "Compactar em → Arquivo ZIP").
   Nome sugerido: `BackCountryBullet_0.1.0_Windows.zip`.
3. Envie o `.zip` de um destes jeitos:
   - **Google Drive / OneDrive**: suba o arquivo → **Compartilhar** → "Qualquer pessoa com o link" → copie o link.
   - **itch.io** (grátis, feito para jogos): crie o projeto, suba o `.zip`, marque "This file will be played in the browser" **desmarcado**
     e o tipo **Windows**. Dá para deixar o jogo como "Restricted" (só quem tem o link/senha baixa).
   - Discord aceita só arquivos pequenos — o jogo passa do limite, use um link.

## 7. O que a outra pessoa faz
1. Baixa o `.zip`.
2. **Botão direito → Extrair tudo** (não rode o jogo de dentro do zip — ele não acha os arquivos).
3. Abre a pasta extraída e dá **dois cliques** em `BackCountry Bullet.exe`.
4. Se aparecer **"O Windows protegeu o computador"**: clique em **Mais informações → Executar assim mesmo**
   (acontece com todo jogo que não tem assinatura digital paga; é normal).

Requisitos: Windows 10 ou 11 de 64 bits e uma placa de vídeo com DirectX 11 ou 12.

## 8. Problemas comuns
| Problema | Causa / solução |
|---|---|
| O jogo abre direto na fase, sem menu | `MenuPrincipal` não está no índice 0 da Scene List |
| "Jogar" não faz nada | a `Caatinga` não está na Scene List (ou está desmarcada) |
| Tudo rosa | material sem shader do URP: selecione o material → **Edit → Rendering → Materials → Convert Selected Built-in Materials to URP** |
| Inimigos parados | faltou o **Bake** do NavMesh antes da build |
| Jogo lento na máquina do amigo | em **Configurações → Imagem** baixe a resolução; ou gere a build com a qualidade **Mobile** como padrão |
| "Falta um arquivo .dll" | mandou só o `.exe`: tem que mandar a pasta inteira (zipada) |
| Antivírus bloqueou | mesmo caso do aviso do Windows: o arquivo não tem assinatura digital; peça para liberar |
