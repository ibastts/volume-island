# VolumeIsland

OSD de volume leve para Windows 10/11 no estilo *Dynamic Island*, usando branco e tons escuros nativos do Windows com animações fluidas em WPF.

## Recursos
- **Animações fluidas (60 fps):** expansão elástica (`BackEase`), pulso no ícone e transição suave da barra de volume.
- **Visual nativo:** pílula escura translúcida com barra e ícones em branco.
- **Zero latência:** monitoramento direto via Windows Core Audio COM (`IAudioEndpointVolumeCallback`).
- **Discreto:** *click-through*, nunca rouba foco (`WS_EX_NOACTIVATE`) e oculta o OSD padrão do Windows 10.
- **Leve:** ~63 MB de RAM, executável único compilado via MSBuild (.NET Framework 4.8).

## Como compilar
```powershell
C:\Windows\Microsoft.NET\Framework64\v4.0.30319\msbuild.exe VolumeIsland.csproj /p:Configuration=Release
```
