<p align="center">
  <img src="VolumeIsland.png" alt="VolumeIsland" width="110">
</p>

<h1 align="center">VolumeIsland</h1>

Indicador de volume ultra-leve para **Windows 10/11** (C# `.NET Framework 4.8` / `WPF` + **Windows Core Audio**), no formato de uma pílula vertical flutuante no canto superior esquerdo da tela. Ele substitui o quadrado preto padrão do Windows por um medidor animado, em que o preenchimento é uma cena viva que muda conforme a cor da tela.

Projetado para ficar residente do boot ao desligamento, sem janela, sem roubar foco e sem pesar em jogos.

<p align="center">
  <img src="docs/animacao.gif" alt="VolumeIsland — os sete elementos originais animados ao mudar o volume" width="820">
</p>

<p align="center">
  <img src="docs/elementos.png" alt="VolumeIsland — Água, Vento, Fogo, Trovão, Terra, Luz e Dark" width="820">
</p>

---

## Principais Recursos

- **Treze elementos animados** — Água, Vento, Fogo, Trovão, Terra, Luz, Dark, Aurora, Sakura, Cosmos, Dunas, Bosque e Farol. Cada elemento tem um símbolo vetorial próprio no menu. Cada cena é desenhada em vetor (WPF `DrawingContext`), sem imagens nem vídeos embutidos, e acompanha o nível do volume em tempo real.
- **Modo Automático pela cor da tela:** a cada aparição, uma amostra de `16 × 10` pixels do monitor principal escolhe o elemento (azul → Água, muito escuro → Dark, muito claro → Luz, vermelho/laranja → Fogo, e assim por diante). A amostra é lida na hora, não é gravada em disco nem transmitida.
- **Animação com inércia:** a barra acompanha os quadros do WPF e conserva o movimento entre ajustes consecutivos. Ao aparecer, a pílula se expande e a cena sobe da base em 390 ms. O número já indica o volume real durante a abertura. Os toques seguintes atualizam o preenchimento sem reiniciar a entrada. O nível se estabiliza em até `0,24 s` e a cena continua em movimento até a saída, parando em `1,85 s`. Segurar a tecla produz um único pulso no número e no ícone. O indicador respeita a opção de reduzir animações do Windows.
- **Dark com eclipse:** céu quase preto, eclipse assimétrico dourado, nuvens de tempestade e feixes de luz descendo sobre uma torre.
- **Zero latência:** o volume vem do callback `IAudioEndpointVolumeCallback` do Windows Core Audio, sem polling, e troca de dispositivo de saída é acompanhada em tempo real.
- **Discreto por design:** janela transparente com *click-through* (`WS_EX_TRANSPARENT`) e sem foco (`WS_EX_NOACTIVATE`). Sobe para o topo (`HWND_TOPMOST`) a cada aparição, então aparece por cima de jogos em janela sem bordas.
- **Oculta o indicador padrão do Windows 10:** interceptado no instante em que abre, via `SetWinEventHook`, inclusive a versão larga com controles de mídia.
- **Ícone na bandeja e menu completo:** clique no ícone, pressione `Ctrl + Alt + F12` ou abra o executável de novo para acessar o menu (fixar um elemento, testar animação, mudar posição, iniciar com o Windows, sair).
- **Instância única:** abrir o executável com o app já rodando só exibe o menu.

<p align="center">
  <img src="docs/dark.png" alt="VolumeIsland — elemento Dark em três volumes" width="460">
</p>

---

## Elementos

As cores abaixo são exemplos testados em telas de cor uniforme. No modo automático, a barra escolhe a cena quando aparece e mantém a escolha até sumir. Em uma tela com várias cores, a proporção de cada tom e a luminosidade também influenciam a escolha.

| Efeito | Cor predominante | Exemplos HEX | Animação |
| --- | --- | --- | --- |
| **Dark** | Preto ou quase preto | `#080C14` · `#191919` | eclipse dourado, nuvens de tempestade, feixes de luz e torre |
| **Luz** | Branco ou quase branco | `#FFFFFF` · `#F4F1E8` | sol radiante e nuvens em movimento |
| **Fogo** | Vermelho ou laranja intenso | `#FF3030` · `#FF7A00` | labaredas em camadas, fagulhas e carvão incandescente |
| **Dunas** | Amarelo ou dourado | `#FFDD00` · `#FFD700` | pirâmides ao pôr do sol, aves e areia ao vento |
| **Terra** | Marrom, ocre ou verde-musgo | `#A0522D` · `#556B2F` | broto, raízes iluminadas e cristais de âmbar |
| **Bosque** | Verde vivo ou verde-limão | `#32CD32` · `#7CFC00` | raios de sol entre as árvores, cogumelos luminosos e vaga-lumes |
| **Vento** | Verde-menta ou cinza médio | `#3CB371` · `#909090` | redemoinho e folhas em espiral |
| **Aurora** | Turquesa ou verde-água | `#40E0D0` · `#7FFFD4` | cortinas de luz, picos nevados e reflexos no lago |
| **Água** | Azul ou ciano | `#1E90FF` · `#00FFFF` | onda quebrando, espuma, bolhas e cardume de peixes |
| **Farol** | Azul acinzentado ou cinza-ardósia | `#778899` · `#93ADC2` | facho de luz giratório, lua e ondas nos rochedos |
| **Cosmos** | Azul-real ou índigo luminoso | `#4169E1` · `#6A5ACD` | planeta com anéis, lua em órbita e estrelas cadentes |
| **Trovão** | Roxo ou violeta | `#800080` · `#8A2BE2` | nuvens de tempestade, chuva e relâmpagos ramificados |
| **Sakura** | Rosa ou fúcsia rosado | `#FF69B4` · `#FF1493` | flores de cerejeira, pétalas ao vento e um torii ao pôr do sol |

<p align="center">
  <img src="docs/paisagens.png" alt="Dunas, Bosque e Farol com o volume em 78%" width="360">
</p>

<p align="center">
  <img src="docs/novos.png" alt="Aurora, Sakura e Cosmos com o volume em 78%" width="360">
</p>

Em `100` a barra fica cheia. No mudo, ela esvazia e o alto-falante exibe um `X`. O indicador some após `1,8 s` sem ajustes.

---

## Desempenho Medido (Windows 10)

Medições da versão anterior com sete efeitos, em um Intel Core i5-7400 (4 núcleos lógicos), Windows 10 Home 19045, com o executável `Release` compilado neste repositório.

| Estado | RAM (Working Set) | RAM privada | CPU |
|---|---:|---:|---:|
| Residente em segundo plano (sem ajustar o volume) | `~64 MB` | `~66 MB` | `0,00%` |
| Animando (`--preview`, os 7 elementos em sequência contínua) | `~67 MB` (pico `68 MB`) | `~76 MB` | `~5,2%` (pico `7,8%`) |

| Métrica | Valor |
|---|---:|
| Executável (`VolumeIsland.exe`) | `175 KB` |
| Tempo de abertura até ficar ocioso | `~295 ms` |
| Threads / handles em repouso | `16` / `536` |
| Código-fonte (C# + XAML) | `~1.900 linhas` em `9` arquivos |

Na versão medida, a CPU de `~5%` do modo `--preview` é o pior caso: a animação roda sem parar. No uso real ela dura `1,85 s` depois de cada ajuste de volume e volta a `0%`.

Para reproduzir a medição, deixe o app aberto e consulte `Get-Process VolumeIsland` no PowerShell.

---

## Estrutura do Projeto

- `App.xaml.cs` — instância única, atalho para reabrir o menu e modo `--preview`
- `MainWindow.xaml` / `MainWindow.xaml.cs` — pílula, animações de entrada e saída, posição, ícone de bandeja, menu e inicialização com o Windows
- `TrayMenuWindow.xaml` / `TrayMenuWindow.xaml.cs` — janela de menu animada em vidro escuro com fechamento ao clicar fora
- `AudioMonitor.cs` — Windows Core Audio (`IAudioEndpointVolume`) por COM, com troca automática de dispositivo padrão
- `WaterGauge.cs` — medidor: easing do preenchimento, fase da animação e desaceleração dos efeitos
- `ElementEffects.cs` — as sete cenas vetoriais originais (Água, Vento, Fogo, Trovão, Terra, Luz e Dark)
- `SkyEffects.cs` — Aurora, Sakura e Cosmos
- `LandscapeEffects.cs` — Dunas, Bosque e Farol
- `ScreenTheme.cs` — amostra de `16 × 10` pixels da tela e escolha automática do elemento
- `WindowsOsdHider.cs` — oculta o indicador de volume padrão do Windows 10 com `SetWinEventHook`
- `VolumeIsland.ico` / `VolumeIsland.png` — ícone com 12 tamanhos de 16 a 256 px, versão simplificada para a bandeja e PNG de 1024 × 1024 px
- `docs/` — imagens e animação usadas neste README
- `build.ps1` — compila o projeto com o MSBuild do .NET Framework

---

## Como Compilar

Requisitos: Windows 10/11. O `.NET Framework 4.x` já vem no sistema, então não é preciso instalar SDK nem Visual Studio.

```powershell
.\build.ps1
.\bin\Release\VolumeIsland.exe
```

O `build.ps1` encerra a instância em execução antes de compilar, porque o executável fica bloqueado enquanto o app roda.

Para ver uma demonstração de cerca de 25 segundos, sem mexer no volume real nem ativar o monitoramento de áudio (funciona também com o app já aberto):

```powershell
.\bin\Release\VolumeIsland.exe --preview
```

## Uso

- **Menu:** clique no ícone da bandeja, `Ctrl + Alt + F12` ou abra o executável novamente.
- **Fixar um elemento:** escolha Água, Vento, Fogo, Trovão, Terra, Luz, Dark, Aurora, Sakura, Cosmos, Dunas, Bosque ou Farol no menu. Em Automático, a escolha vem das cores da tela.
- **Posição:** superior esquerda (padrão), abaixo do Square, topo central ou parte inferior.
- **Iniciar com o Windows:** marque a opção no menu. Fica registrada em `HKCU\Software\Microsoft\Windows\CurrentVersion\Run`.
- **Jogos:** em tela cheia exclusiva o Windows bloqueia qualquer overlay. Use o modo janela sem bordas para o indicador aparecer por cima. Se o jogo bloquear a leitura da tela, o modo Automático cai em Água, e vale fixar um elemento.
