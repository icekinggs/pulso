# Pulso

Otimizador de PC para jogos. App nativo do Windows 10/11, de menos de 100 KB, que roda sem instalar nada além dele.

**Baixar:** [dist/Pulso-Setup.exe](dist/Pulso-Setup.exe). Abra, clique em Instalar e pronto.

Todos os ajustes são reversíveis: o Pulso guarda os valores originais antes de mudar qualquer coisa e cria um ponto de restauração do Windows.

## Desenvolvimento

- `build.ps1` compila com o compilador do .NET Framework 4.8 que já vem no Windows e roda os autotestes.
- `publicar.ps1 2.0.1 "o que mudou"` publica uma versão nova. Os apps instalados avisam da atualização quando abrem.
