# VolumeIsland

Indicador de volume para Windows 10 e 11 em WPF (.NET Framework 4.8). A barra vertical aparece no canto superior esquerdo da área útil da tela principal.

## Como funciona

O modo **Automático** vem ativo ao iniciar. A cada aparição, a barra escolhe um efeito com base nas cores da tela e o mantém até sumir. As animações acompanham o volume e desaceleram após o último ajuste.

| Cena predominante | Efeito |
| --- | --- |
| Azul ou ciano | Água com onda quebrando, espuma, bolhas e peixes |
| Preta ou muito escura | Dark com eclipse, anéis em órbita e névoa violeta |
| Branca ou muito clara | Luz com sol radiante e nuvens em movimento |
| Marrom, ocre ou verde-musgo | Terra com broto, raízes iluminadas e cristais de âmbar |
| Verde-menta ou cinza médio | Vento com redemoinho e folhas em espiral |
| Vermelho ou laranja intenso | Fogo com labaredas em camadas, fagulhas e carvão incandescente |
| Roxo ou violeta | Trovão com nuvens de tempestade, chuva e relâmpagos ramificados |

- O app analisa uma amostra de 16 × 10 cores na área central do monitor principal. Não armazena imagens em disco nem transmite dados. Se um jogo bloquear a leitura da tela, o efeito pode ficar em água. Escolha um efeito fixo para dispensar essa leitura.
- Em 100, a barra fica cheia. No mudo, ela esvazia e o alto-falante exibe um X.
- O indicador desaparece após 1,8 segundo de inatividade. As animações param quando a barra some.
- O app acompanha o volume pelo Windows Core Audio, deixa os cliques passarem e oculta o indicador padrão do Windows 10.

O ícone inicia oculto. Pressione **Ctrl + Alt + F12** ou abra o executável novamente para acessar o menu. Você pode fixar um efeito, testar a animação, mudar a posição, exibir o ícone da bandeja, configurar a inicialização com o Windows ou sair. Ao reiniciar, o app volta ao modo Automático no canto superior esquerdo e oculta o ícone.

## Compilar e executar

No PowerShell, na pasta do projeto, feche a instância em execução antes de recompilar o mesmo executável.

```powershell
C:\Windows\Microsoft.NET\Framework64\v4.0.30319\MSBuild.exe VolumeIsland.csproj /p:Configuration=Release
.\bin\Release\VolumeIsland.exe
```

Para ver uma demonstração de cerca de 14 segundos sem alterar o volume real nem ativar o monitoramento de áudio, execute o comando abaixo. A demonstração também funciona com o app já aberto.

```powershell
.\bin\Release\VolumeIsland.exe --preview
```
