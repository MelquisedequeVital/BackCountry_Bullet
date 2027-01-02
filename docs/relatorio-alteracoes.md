# Relatório de alterações: cenário e jogabilidade

Data: 01/01/2027. Branch: `feat/caatinga-jogabilidade`. Unity 6000.6.0f1, URP.
A correção do NavMesh está no commit `62a1416`; as etapas 1 a 4 e este relatório, no commit seguinte.

## 1. Resumo

- 62 das 82 casas saíram da cena. As 20 que ficaram não mudaram nada.
- O espaço liberado virou caatinga seca: cerca de 4.200 plantas e 150 mil tufos de capim, gerados por seed.
- Andar com a arma na mão tem a velocidade normal. Só mirar (botão direito) deixa lento.
- **A esquiva mudou do botão direito para o Ctrl esquerdo.**
- Há dois controles de sensibilidade do mouse, no menu e na pausa.
- Tiro na cabeça causa 1,25x do dano no corpo.
- O jogo ficou mais rápido que o original nos 3 pontos medidos (17% a 24% menos tempo por quadro).

## 2. O que mudou em cada etapa

### Antes do plano: inimigos parados
- **O quê:** os inimigos da vila não andavam. O defeito já estava no GitHub, não nasceu na build.
- **Causa:** o arquivo do NavMesh é binário, mas o git o tratava como texto e o corrompeu.
- **Como:** NavMesh refeito e a linha `NavMesh-*.asset binary` no `.gitattributes`.

### Etapa 1: casas e vegetação
- **O quê:** remoção de 62 casas e 10 enfeites, só da cena. Prefabs, modelos e materiais continuam no projeto.
- **Como:** um gerador de editor distribui umbuzeiro, catingueira, jurema, mandacaru, facheiro, xique-xique, macambira, coroa-de-frade, arbusto seco, galho caído e capim. Ele respeita a estrada, as casas, as rotas dos inimigos, os gatilhos e a inclinação.
- **Por quê assim:** todas as plantas usam um só material e têm LOD, sem nenhum script rodando por planta. Só as plantas de tronco (umbuzeiro, catingueira, mandacaru, facheiro) têm colisor.
- O NavMesh foi refeito para liberar o lugar das casas e desviar dos troncos.
- O verde dos 8 cactos antigos da estrada foi ajustado para combinar com os novos.

### Etapa 2: velocidade e mira
- **O quê:** a lentidão que valia com a arma na mão agora vale só ao mirar. Mirando não se corre.
- **Como:** mirar é segurar o botão direito com a arma na mão. Esquivar, cair, conversar ou pausar cancela a mira. A volta à velocidade normal leva cerca de 0,27 s.
- **Por quê a esquiva mudou de tecla:** ela usava o botão direito. Menus, placa do bar, diálogos e roteiro já citam o Ctrl.
- A animação acompanha a velocidade real: o valor enviado ao Animator é igual à velocidade medida.

### Etapa 3: sensibilidade
- **O quê:** "Sensibilidade normal" e "Sensibilidade ao mirar", de 0,10x a 3,00x, com valor na tela e botão "Restaurar padrão".
- **Como:** ficam em Configurações > Controles, no menu e na pausa. Valem na hora e ficam salvas entre sessões. 1,00x é o comportamento de antes.
- O movimento do mouse não é multiplicado por `Time.deltaTime`. O controle (gamepad) não é afetado.

### Etapa 4: dano na cabeça
- **O quê:** cada um dos 4 prefabs de inimigo tem um colisor preso ao osso da cabeça, com multiplicador 1,25.
- **Como:** o tiro continua sendo um raio só, com um único dano. Se esse raio passa pela cabeça do inimigo atingido, o dano é multiplicado. Parede na frente bloqueia.
- **Arredondamento:** não há. Dano e vida são `float`: 25 x 1,25 = 31,25.
- **Ponto fraco:** com o robô laranja cansado ou o chefe atordoado vale só o x1,5 que já existia. Os bônus não se somam.
- Vale só para a arma. Não existe ataque especial do jogador no código, nem stamina.

## 3. Arquivos

### Criados
| Arquivo | Motivo |
|---|---|
| `Assets/_Project/Editor/CaatingaSecaConfig.cs` | parâmetros da vegetação |
| `Assets/_Project/Editor/CaatingaSecaMalhas.cs` | cria as plantas low poly |
| `Assets/_Project/Editor/CaatingaSecaGerador.cs` | distribui, limpa e gera de novo |
| `Assets/_Project/Environment/CaatingaSeca/` | configuração, material, paleta, malhas e 16 prefabs |
| `Assets/Scripts/Jogador/SensibilidadeDaCamera.cs` | guarda as duas sensibilidades |
| `Assets/Scripts/Tiro/PontoDaCabeca.cs` | marca a cabeça e guarda o multiplicador |
| `docs/relatorio-alteracoes.md` | este relatório |

### Alterados
| Arquivo | Motivo |
|---|---|
| `Assets/_Project/Scenes/Caatinga.unity` | casas removidas e vegetação nova |
| `Assets/_Project/Scenes/Caatinga/NavMesh-NavMesh.asset` | NavMesh refeito |
| `Assets/_Project/Environment/Terrain/Caatinga_TerrainData.asset` | camada do capim |
| `Assets/_Project/Environment/Materials/M_DarkGreen2_Cacto.mat`, `M_DarkGreen2_Mandacaru.mat` | verde menos azulado |
| `Assets/_Project/Environment/Prefabs/Placa_Comandos.prefab` | mirar e a nova tecla da esquiva |
| `Assets/Scripts/Jogador/EquiparArma.cs` | mira, velocidades e sensibilidade em uso |
| `Assets/Scripts/Esquiva/Esquiva.cs` | tecla da esquiva ajustável |
| `Assets/Scripts/Tiro/DisparoRaycast.cs` | dano na cabeça |
| `Assets/Scripts/Fluxo/MenuConfiguracoes.cs` | controles de sensibilidade |
| `Assets/Terceiros/Starter Assets/.../ThirdPersonController.cs`, `InterfacesDoControlador.cs` | aplicam a sensibilidade ao mouse (já eram versões modificadas pelo projeto) |
| `Assets/Scenes/MenuPrincipal.unity`, `Assets/UI/Telas/Resources/TelasDoJogo.prefab` | sliders, botão e lista de teclas |
| `Assets/Prefabs/Inimigos/InimigoTutorial1.prefab`, `InimigoTutorial2.prefab`, `InimigoTutorial3.prefab`, `Boss/Boss.prefab` | colisor da cabeça |
| Diálogos `NPCTutorial2_Conversa.asset` e `NPCTutorial3_Conversa.asset` | nova tecla nas dicas |
| `Assets/Roteiro/Tutorial/` (3 arquivos) e `Assets/Documentacao/` (2 arquivos) | nova tecla e novo comportamento |

`Assets/ThirdParty/` e `ProjectSettings/` não mudaram. A Unity acrescentou sozinha o componente padrão de luz da URP a 6 luzes da cena. As fontes Anton e Oswald já estavam modificadas antes; a Unity regrava o atlas delas quando mostra letras novas.

## 4. Valores antes e depois

| Velocidade (m/s) | Antes | Depois |
|---|---|---|
| Desarmado, andando | 2,00 | 2,00 |
| Desarmado, correndo | 5,33 | 5,33 |
| Armado sem mirar, andando | 1,22 | 2,00 |
| Armado sem mirar, correndo | não corria | 5,33 |
| Mirando | não existia | 1,22, sem correr |

| Sensibilidade do mouse | Antes | Depois |
|---|---|---|
| Normal | fixa | 1,00x (0,10 a 3,00) |
| Ao mirar | fixa | 1,00x (0,10 a 3,00) |

| Dano por tiro | Corpo, antes e depois | Cabeça, antes | Cabeça, depois | Razão |
|---|---|---|---|---|
| InimigoTutorial1 (azul) | 25 | 25 | 31,25 | 1,25 |
| InimigoTutorial2 (roxo) | 25 | 25 | 31,25 | 1,25 |
| InimigoTutorial3 (laranja), com armadura | 3,75 | 3,75 | 4,6875 | 1,25 |
| InimigoTutorial3, cansado | 37,5 | 37,5 | 37,5 | não acumula |
| Chefe, com armadura | 2,5 | 2,5 | 3,125 | 1,25 |
| Chefe, atordoado | 37,5 | 37,5 | 37,5 | não acumula |

## 5. Desempenho

Medido no Play do Editor, 1920x1080, iluminação Noite, RTX 3050 Laptop. Tempos em ms, média das medianas de 2 rodadas de 461 quadros.

| Ponto | Versão | Quadro | CPU | GPU | Draw calls | SetPass | Triângulos |
|---|---|---|---|---|---|---|---|
| Vila | original | 9,92 | 4,02 | 9,45 | 818 | 107 | 8,71 mi |
| | pós-casas | 7,73 | 3,65 | 7,09 | 712 | 119 | 4,37 mi |
| | **final** | **8,07** | 4,05 | 7,37 | 765 | 119 | 4,84 mi |
| Meio da estrada | original | 9,55 | 4,02 | 8,90 | 1121 | 125 | 7,49 mi |
| | pós-casas | 7,72 | 3,60 | 7,06 | 1041 | 138 | 3,93 mi |
| | **final** | **7,96** | 4,23 | 7,31 | 1100 | 146 | 4,27 mi |
| Vista aberta | original | 12,09 | 4,80 | 11,45 | 993 | 111 | 10,16 mi |
| | pós-casas | 8,95 | 3,74 | 8,17 | 940 | 114 | 5,11 mi |
| | **final** | **9,23** | 4,66 | 8,63 | 1009 | 117 | 5,58 mi |

A vegetação custou de 3% a 4% de tempo de quadro sobre a versão pós-casas. O limite era 15%. A CPU subiu de 11% a 25%, mas quem limita o quadro é a GPU.

Pontos da câmera (posição e rotação): vila (440; 22,2; 387) e (3; 80; 0), meio (519; 22; 436) e (3; 215; 0), vista (566; 32; 512) e (10; 222; 0).

## 6. Testes

### Testado, com resultado correto
- **Console:** nenhum erro ou aviso novo nos testes finais. Os 4 avisos de compilação do Starter Assets já existiam.
- **Casas:** as 72 remoções são exatamente as aprovadas. Os 35 objetos que ficaram no grupo `Vila_Casas` estão idênticos em posição, rotação, escala, materiais e colisores.
- **Cena:** nenhum script perdido e nenhuma referência quebrada.
- **Gerador:** limpar e gerar de novo dá resultado idêntico e não mexe em mais nada.
- **Velocidade, esquiva e pulo:** medidos em Play, desarmado, armado e mirando.
- **Sensibilidade:** com 2,00x e 0,50x a câmera girou 40° e 10° para o mesmo movimento (20° no padrão). Os valores voltaram após parar e iniciar o Play. "Restaurar padrão" funciona.
- **Dano:** corpo e cabeça nos 4 inimigos, de frente, de lado e por trás, com um dano por tiro. Com parede na frente o dano foi zero.
- **Inimigos:** os 6 da vila têm caminho completo até o jogador. Com a vegetação pronta, o azul e o laranja chegaram a 1,5 m; o roxo luta de longe.

A entrada de teclado e mouse foi simulada por código, não por uma pessoa.

### Não testado
- Controle (gamepad): o código não passa pela nova sensibilidade, mas não houve teste com o aparelho.
- Arrastar os sliders com o mouse real: foram mudados por código.
- Uma partida completa do bar até o chefe, e a perseguição do chefe na arena dele.
- Desempenho nas iluminações de manhã e tarde.
- Jogar a fase dentro das builds. As de Windows e Linux foram refeitas com estas mudanças, sem erros. A de Windows abriu em segundo plano, sem erro no log; a de Linux nunca foi executada.
- Ctrl esquerdo combinado com outras teclas dentro do Editor, onde pode acionar atalhos da Unity.

## 7. Como ajustar

| O quê | Onde no Inspector |
|---|---|
| Velocidade armado e mirando, rapidez da troca | `Jogador.prefab` > Equipar Arma > Movimento Armado: `Velocidade Sem Mirar`, `Velocidade Mirando`, `Transicao Da Mira` |
| Tecla da esquiva | `Jogador.prefab` > Esquiva > `Tecla Esquiva` |
| Dano do tiro | `Jogador.prefab` > Disparo Raycast > `Dano` |
| Multiplicador da cabeça | prefab do inimigo > objeto `ColisorDaCabeca` > Ponto Da Cabeca > `Multiplicador` |
| Faixa e padrão da sensibilidade | constantes no topo de `SensibilidadeDaCamera.cs` (e mínimo/máximo nos sliders) |

**Regenerar a vegetação**
1. Abra a cena `Caatinga`.
2. Selecione `Assets/_Project/Environment/CaatingaSeca/CaatingaSeca.asset`.
3. Mude `Seed`, `Densidade Geral`, `Clareiras` ou os valores por espécie.
4. Clique em **Gerar de novo**. **Limpar o que foi gerado** remove tudo. Os dois também estão no menu Backcountry Bullet > Caatinga Seca.
5. Refaça o bake do NavMesh, porque os troncos mudam de lugar, e salve a cena.

Não edite à mão o grupo `Cenario/Vegetacao_CaatingaSeca`: ele é recriado a cada geração.

## 8. Problemas, pendências e sugestões

- **Dificuldade:** antes era preciso guardar a arma para correr do robô laranja. Agora dá para correr armado, então a luta pode ficar mais fácil. A fala da Dona Socorro ("Guarda a arma, que ela pesa") perdeu parte do sentido. Para voltar ao peso antigo, reduza `Velocidade Sem Mirar`.
- **Mirar não muda a câmera:** ela já fica no ombro com a arma na mão. Um zoom leve ao mirar deixaria a ação mais clara.
- **Tiro na cabeça não tem aviso:** som ou cor na mira ajudaria o jogador a perceber.
- **Arquivo da cena:** `Caatinga.unity` cresceu cerca de 340 mil linhas com as plantas. Evite duas pessoas editando a cena ao mesmo tempo.
- **Merge:** quem tiver o projeto antigo precisa da linha nova do `.gitattributes` para não corromper o NavMesh de novo.
- **Recompilar com o Play aberto** gerou erros repetidos em `IndicadorDeMunicao.cs:57`, arquivo que não foi alterado. A causa provável é o script perder os dados na recompilação. Não voltou a ocorrer depois de reiniciar o Play.
- **Coautoria:** dois commits antigos (`508eac5` e `6cde316`), só na branch local `cenario/correcao-caatinga`, ainda têm a linha de coautoria. Não foram reescritos.

## 9. Casas removidas e mantidas

"Perto da estrada" é o centro da casa a até 20 m do eixo da estrada. Saíram as casas a menos de 25 m, de parede a parede, de uma que ficou.

### Mantidas (20)
| Nome | Posição | Motivo |
|---|---|---|
| Casa_Abandonada_01 | (447,5; 19,4; 400,1) | perto da estrada: intacta |
| Casa_Abandonada_04 | (483,4; 19,1; 410,8) | perto da estrada: intacta |
| Casa_Abandonada_09 | (529,2; 16,0; 480,2) | perto da estrada: intacta |
| Casa_Abandonada_13 | (539,7; 16,0; 500,3) | perto da estrada: intacta |
| Casa_Assombrada_01 | (557,6; 18,8; 523,6) | perto da estrada: intacta |
| Casa_Cabana_01 | (420,4; 19,9; 370,9) | perto da estrada: intacta |
| Casa_Cabana_06 | (476,1; 18,6; 334,4) | isolada depois da limpeza (27 m da mais próxima) |
| Casa_Cabana_11 | (506,1; 19,0; 384,3) | perto da estrada: intacta |
| Casa_Cabana_18 | (499,0; 19,3; 443,7) | perto da estrada: intacta |
| Casa_Cabana_21 | (543,2; 18,3; 449,0) | perto da estrada: intacta |
| Casa_Cabana_26 | (509,1; 19,5; 461,5) | perto da estrada: intacta |
| Casa_Musgo_01 | (467,6; 19,4; 399,1) | perto da estrada: intacta |
| Casa_Musgo_05 | (498,8; 18,8; 378,6) | perto da estrada: intacta |
| Casa_Musgo_09 | (497,4; 19,3; 431,7) | perto da estrada: intacta |
| Casa_Musgo_11 | (558,6; 18,1; 400,4) | isolada depois da limpeza (30 m), fundo da praça |
| Casa_Musgo_14 | (539,7; 16,9; 489,0) | perto da estrada: intacta |
| Casa_TelhadoEnferrujado_01 | (432,9; 19,9; 372,3) | perto da estrada: intacta |
| Casa_TelhadoEnferrujado_05 | (476,4; 18,9; 371,9) | perto da estrada: intacta |
| Casa_TelhadoEnferrujado_11 | (507,9; 20,0; 451,1) | perto da estrada: intacta |
| Casa_TelhadoEnferrujado_13 | (538,8; 18,6; 439,6) | perto da estrada: intacta |

### Removidas (62)
| Nome | Posição | Motivo |
|---|---|---|
| Capela_Ruina_01 | (483,5; 18,9; 366,3) | colada: a 9 m de Casa_TelhadoEnferrujado_05 (centro a centro) |
| Capela_Ruina_02 | (469,7; 19,6; 457,1) | colada: a 32 m de Casa_Cabana_18 (centro a centro) |
| Casa_Abandonada_02 | (457,3; 19,5; 430,1) | colada: a 32 m de Casa_Abandonada_01 (centro a centro) |
| Casa_Abandonada_03 | (440,5; 19,7; 409,2) | colada: a 11 m de Casa_Abandonada_01 (centro a centro) |
| Casa_Abandonada_05 | (458,9; 19,4; 408,3) | colada: a 13 m de Casa_Musgo_01 (centro a centro) |
| Casa_Abandonada_06 | (518,3; 18,7; 381,6) | colada: a 12 m de Casa_Cabana_11 (centro a centro) |
| Casa_Abandonada_07 | (482,2; 19,6; 458,4) | colada: a 22 m de Casa_Cabana_18 (centro a centro) |
| Casa_Abandonada_08 | (571,7; 19,5; 456,8) | colada: a 30 m de Casa_Cabana_21 (centro a centro) |
| Casa_Abandonada_10 | (513,0; 15,9; 498,5) | colada: a 24 m de Casa_Abandonada_09 (centro a centro) |
| Casa_Abandonada_11 | (523,4; 16,0; 491,0) | colada: a 12 m de Casa_Abandonada_09 (centro a centro) |
| Casa_Abandonada_12 | (511,4; 15,9; 511,7) | colada: a 31 m de Casa_Abandonada_13 (centro a centro) |
| Casa_Cabana_02 | (450,9; 19,6; 420,1) | colada: a 20 m de Casa_Abandonada_01 (centro a centro) |
| Casa_Cabana_03 | (472,8; 19,2; 429,2) | colada: a 21 m de Casa_Abandonada_04 (centro a centro) |
| Casa_Cabana_04 | (470,1; 19,4; 419,7) | colada: a 16 m de Casa_Abandonada_04 (centro a centro) |
| Casa_Cabana_05 | (449,5; 19,5; 438,0) | colada: a 38 m de Casa_Abandonada_01 (centro a centro) |
| Casa_Cabana_07 | (501,3; 18,4; 346,4) | colada: a 28 m de Casa_Cabana_06 (centro a centro) |
| Casa_Cabana_08 | (479,5; 18,5; 353,1) | colada: a 19 m de Casa_Cabana_06 (centro a centro) |
| Casa_Cabana_09 | (461,9; 19,4; 417,2) | colada: a 19 m de Casa_Musgo_01 (centro a centro) |
| Casa_Cabana_10 | (492,5; 18,8; 372,3) | colada: a 9 m de Casa_Musgo_05 (centro a centro) |
| Casa_Cabana_12 | (492,6; 19,3; 440,2) | colada: a 7 m de Casa_Cabana_18 (centro a centro) |
| Casa_Cabana_13 | (528,7; 19,0; 380,0) | colada: a 23 m de Casa_Cabana_11 (centro a centro) |
| Casa_Cabana_14 | (507,9; 18,7; 369,7) | colada: a 13 m de Casa_Musgo_05 (centro a centro) |
| Casa_Cabana_15 | (486,7; 19,2; 434,2) | colada: a 11 m de Casa_Musgo_09 (centro a centro) |
| Casa_Cabana_16 | (467,6; 19,4; 413,5) | colada: a 14 m de Casa_Musgo_01 (centro a centro) |
| Casa_Cabana_17 | (563,5; 18,2; 419,9) | colada: a 20 m de Casa_Musgo_11 (centro a centro) |
| Casa_Cabana_19 | (480,1; 19,2; 430,3) | colada: a 17 m de Casa_Musgo_09 (centro a centro) |
| Casa_Cabana_20 | (557,6; 18,4; 429,6) | colada: a 21 m de Casa_TelhadoEnferrujado_13 (centro a centro) |
| Casa_Cabana_22 | (496,4; 19,0; 480,4) | colada: a 23 m de Casa_Cabana_26 (centro a centro) |
| Casa_Cabana_23 | (546,6; 18,5; 441,4) | colada: a 8 m de Casa_TelhadoEnferrujado_13 (centro a centro) |
| Casa_Cabana_24 | (568,5; 18,4; 431,5) | colada: a 31 m de Casa_Cabana_21 (centro a centro) |
| Casa_Cabana_25 | (501,8; 16,7; 495,5) | colada: a 31 m de Casa_Abandonada_09 (centro a centro) |
| Casa_Cabana_27 | (509,6; 18,8; 489,4) | colada: a 22 m de Casa_Abandonada_09 (centro a centro) |
| Casa_Cabana_28 | (592,7; 20,9; 462,8) | colada: a 51 m de Casa_Cabana_21 (centro a centro) |
| Casa_Cabana_29 | (522,6; 15,9; 523,6) | colada: a 29 m de Casa_Abandonada_13 (centro a centro) |
| Casa_Cabana_30 | (516,0; 15,9; 521,7) | colada: a 32 m de Casa_Abandonada_13 (centro a centro) |
| Casa_Musgo_02 | (462,5; 19,6; 444,8) | colada: a 37 m de Casa_Cabana_18 (centro a centro) |
| Casa_Musgo_03 | (465,3; 19,3; 348,2) | colada: a 18 m de Casa_Cabana_06 (centro a centro) |
| Casa_Musgo_04 | (493,9; 18,4; 341,4) | colada: a 19 m de Casa_Cabana_06 (centro a centro) |
| Casa_Musgo_06 | (527,7; 18,7; 370,3) | colada: a 26 m de Casa_Cabana_11 (centro a centro) |
| Casa_Musgo_07 | (534,9; 19,0; 386,4) | colada: a 28 m de Casa_Musgo_11 (centro a centro) |
| Casa_Musgo_08 | (478,2; 19,6; 443,9) | colada: a 21 m de Casa_Cabana_18 (centro a centro) |
| Casa_Musgo_10 | (489,9; 19,6; 449,5) | colada: a 11 m de Casa_Cabana_18 (centro a centro) |
| Casa_Musgo_12 | (561,6; 18,2; 410,9) | colada: a 11 m de Casa_Musgo_11 (centro a centro) |
| Casa_Musgo_13 | (506,0; 17,6; 470,3) | colada: a 9 m de Casa_Cabana_26 (centro a centro) |
| Casa_TelhadoEnferrujado_02 | (465,0; 19,3; 362,0) | colada: a 15 m de Casa_TelhadoEnferrujado_05 (centro a centro) |
| Casa_TelhadoEnferrujado_03 | (500,5; 18,5; 361,2) | colada: a 17 m de Casa_Musgo_05 (centro a centro) |
| Casa_TelhadoEnferrujado_04 | (513,6; 18,5; 361,8) | colada: a 22 m de Casa_Musgo_05 (centro a centro) |
| Casa_TelhadoEnferrujado_06 | (488,0; 18,5; 350,6) | colada: a 20 m de Casa_Cabana_06 (centro a centro) |
| Casa_TelhadoEnferrujado_07 | (517,0; 18,7; 371,2) | colada: a 17 m de Casa_Cabana_11 (centro a centro) |
| Casa_TelhadoEnferrujado_08 | (493,3; 19,8; 464,7) | colada: a 16 m de Casa_Cabana_26 (centro a centro) |
| Casa_TelhadoEnferrujado_09 | (486,5; 19,2; 422,3) | colada: a 12 m de Casa_Abandonada_04 (centro a centro) |
| Casa_TelhadoEnferrujado_10 | (553,2; 18,5; 447,3) | colada: a 10 m de Casa_Cabana_21 (centro a centro) |
| Casa_TelhadoEnferrujado_12 | (515,0; 17,4; 472,4) | colada: a 12 m de Casa_Cabana_26 (centro a centro) |
| Casa_TelhadoEnferrujado_14 | (578,7; 21,2; 440,8) | colada: a 36 m de Casa_Cabana_21 (centro a centro) |
| Casa_TelhadoEnferrujado_15 | (485,9; 19,8; 470,1) | colada: a 25 m de Casa_Cabana_26 (centro a centro) |
| Casa_TelhadoEnferrujado_16 | (530,1; 16,0; 502,9) | colada: a 10 m de Casa_Abandonada_13 (centro a centro) |
| Casa_TelhadoEnferrujado_17 | (539,8; 16,1; 510,0) | colada: a 10 m de Casa_Abandonada_13 (centro a centro) |
| Casa_TelhadoEnferrujado_18 | (529,1; 15,9; 515,2) | colada: a 18 m de Casa_Abandonada_13 (centro a centro) |
| Casa_TelhadoEnferrujado_19 | (581,4; 20,5; 484,0) | colada: a 42 m de Casa_Musgo_14 (centro a centro) |
| Casa_TelhadoEnferrujado_20 | (581,5; 20,7; 467,9) | colada: a 43 m de Casa_Cabana_21 (centro a centro) |
| Casa_TelhadoEnferrujado_21 | (569,7; 20,0; 467,2) | colada: a 32 m de Casa_Cabana_21 (centro a centro) |
| Casa_TelhadoEnferrujado_22 | (575,3; 20,5; 477,3) | colada: a 37 m de Casa_Musgo_14 (centro a centro) |

### Enfeites removidos (10)
| Nome | Posição | Motivo |
|---|---|---|
| Bicicleta_03 | (498,3; 16,6; 500,5) | enfeite das casas removidas |
| Bicicleta_05 | (496,4; 18,4; 336,5) | enfeite das casas removidas |
| Bicicleta_07 | (457,4; 19,5; 418,0) | enfeite das casas removidas |
| Bicicleta_10 | (528,9; 19,1; 388,1) | enfeite das casas removidas |
| Bicicleta_12 | (490,5; 19,0; 368,1) | enfeite das casas removidas |
| Bicicleta_13 | (550,6; 18,6; 440,7) | enfeite das casas removidas |
| Bicicleta_14 | (512,6; 16,0; 518,8) | enfeite das casas removidas |
| Carro_Velho_05 | (475,6; 19,8; 469,8) | enfeite das casas removidas |
| Carro_Velho_07 | (447,1; 19,6; 428,6) | enfeite das casas removidas |
| Carro_Velho_10 | (520,8; 18,5; 355,9) | enfeite das casas removidas |
