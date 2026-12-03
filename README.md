<p align="center">
  <img src="docs/icon.png" width="88" alt="">
</p>

<h1 align="center">Pulso</h1>

<p align="center">
  Otimizador de PC para jogos. Nativo do Windows, com menos de 100 KB e tudo reversível.
</p>

<p align="center">
  <a href="https://github.com/icekinggs/pulso/releases/latest/download/Pulso-Setup.exe"><b>Baixar o Pulso</b></a>
  &nbsp;·&nbsp;
  <a href="#o-que-ele-muda">O que ele muda</a>
  &nbsp;·&nbsp;
  <a href="#perguntas-frequentes">Perguntas frequentes</a>
</p>

<p align="center">
  <a href="https://github.com/icekinggs/pulso/releases/latest"><img src="https://img.shields.io/github/v/release/icekinggs/pulso?label=vers%C3%A3o&color=d4ff3a&labelColor=151715" alt="versão"></a>
  <img src="https://img.shields.io/badge/Windows-10%20%7C%2011-d4ff3a?labelColor=151715" alt="Windows 10 e 11">
  <a href="https://github.com/icekinggs/pulso/actions/workflows/build.yml"><img src="https://github.com/icekinggs/pulso/actions/workflows/build.yml/badge.svg" alt="build"></a>
</p>

<p align="center">
  <img src="docs/app.png" width="820" alt="Tela principal do Pulso com os ajustes e o hardware do PC">
</p>

## Por que o Pulso

- **Ajustes que fazem diferença de verdade.** São nove mudanças no Windows, cada uma explicada na tela e documentada abaixo. Não tem "limpador de RAM", não tem placebo.
- **Leve.** Um único `.exe` com menos de 100 KB. Abre na hora e não fica rodando em segundo plano.
- **Reversível.** Antes de mudar qualquer coisa, o Pulso guarda o valor original e cria um ponto de restauração do Windows. "Desfazer tudo" volta o PC exatamente como estava.
- **Se atualiza sozinho.** Quando sai uma versão nova, o app avisa e se atualiza com um clique.
- **Código aberto.** Tudo o que ele faz está neste repositório.

## Como instalar

1. [Baixe o `Pulso-Setup.exe`](https://github.com/icekinggs/pulso/releases/latest/download/Pulso-Setup.exe).
2. Abra e aceite o pedido de administrador. Ele é necessário para mudar as configurações do sistema.
3. Clique em **Instalar**. O Pulso aparece no menu Iniciar e, se você quiser, na área de trabalho.
4. Ligue os ajustes que quiser, clique em **Otimizar agora** e reinicie o PC.

> **"O Windows protegeu o computador"?** Isso aparece porque o app ainda não tem assinatura digital paga. Clique em **Mais informações** e depois em **Executar assim mesmo**.

<p align="center">
  <img src="docs/instalar.png" width="620" alt="Tela de instalação do Pulso">
</p>

## O que ele muda

Cada ajuste pode ser ligado ou desligado. Todos vêm ligados, menos o do mouse, que muda a sensação de uso no dia a dia.

| Ajuste | Melhora | O que muda no Windows |
|---|---|---|
| **Energia no máximo** | FPS | Ativa o plano **Desempenho Máximo** (ou Alto Desempenho, se não existir) e desliga a limitação de energia dos programas (`PowerThrottlingOff`). |
| **Prioridade para jogos** | FPS | Perfil de multimídia do Windows: `GPU Priority = 8`, `Priority = 6` e `Scheduling Category = High` para jogos, `SystemResponsiveness = 10`, e mais tempo de processador para o app em primeiro plano (`Win32PrioritySeparation = 0x26`). |
| **Modo de Jogo** | estabilidade | Liga o Modo de Jogo (`AutoGameModeEnabled`). |
| **Gravação do Xbox desligada** | FPS | Desliga a gravação em segundo plano do Xbox Game Bar (`GameDVR_Enabled`, `AppCaptureEnabled`). |
| **GPU gerencia a própria memória** | latência | Liga o agendamento de GPU acelerado por hardware (`HwSchMode = 2`). Só tem efeito em placas compatíveis. |
| **Jogos em janela otimizados** | FPS | Liga a otimização de jogos em janela do Windows 11 (`SwapEffectUpgradeEnable=1`). |
| **Windows mais leve** | fluidez | Desliga transparência e animações da área de trabalho. |
| **Rede com menos atraso** | ping | Desliga o algoritmo de Nagle (`TcpAckFrequency`, `TCPNoDelay`) nas placas de rede em uso e o limite de rede para multimídia (`NetworkThrottlingIndex`). |
| **Mouse sem aceleração** | mira | Desliga "Aumentar precisão do ponteiro": o mesmo gesto da mão vira sempre o mesmo movimento na tela. |

Os valores exatos e os caminhos do registro estão em [`src/Engine.cs`](src/Engine.cs).

## Segurança

- **Backup de tudo.** O valor original de cada configuração fica salvo em `C:\ProgramData\Pulso\backup.txt` antes da primeira mudança. Nunca é sobrescrito.
- **Ponto de restauração** do Windows antes da primeira otimização, quando o Windows permite (ele aceita um por dia).
- **Desinstalar desfaz tudo.** Removendo o Pulso por Configurações → Aplicativos, os ajustes voltam ao original antes de o app sair.
- **Sem coleta de dados.** O único acesso à internet é a checagem de atualização neste repositório.
- **Atualização verificada.** Antes de instalar uma versão nova, o app confere o hash SHA-256 do arquivo baixado com o publicado em [`versao.txt`](versao.txt).

## Perguntas frequentes

**Quantos FPS eu vou ganhar?**
Depende do PC. Em máquinas com o Windows "de fábrica", notebooks e PCs mais fracos, a diferença costuma ser maior: menos travadinhas e FPS mínimo mais alto. Em PCs já bem configurados o ganho é pequeno. Nenhum programa substitui um driver de vídeo atualizado e uma configuração gráfica certa no jogo.

**Funciona em notebook?**
Sim. Só jogue na tomada: com o plano de energia no máximo, a bateria dura menos.

**O antivírus reclamou. É vírus?**
Não. O Pulso muda configurações do sistema e não tem assinatura digital paga, e alguns antivírus desconfiam disso. O código inteiro está aqui para quem quiser conferir.

**Como volto tudo ao normal?**
Abra o Pulso e clique em **Desfazer tudo**, ou desinstale o app. Os dois restauram os valores originais.

**Preciso reiniciar?**
Para todos os ajustes valerem, sim. O app oferece o botão "Reiniciar agora".

## Para desenvolvedores

Não precisa instalar nada além do Windows: o build usa o compilador do .NET Framework 4.8 que já vem no sistema.

```powershell
.\build.ps1    # compila e roda os autotestes -> dist\Pulso-Setup.exe
```

| Arquivo | O que tem |
|---|---|
| `src/Engine.cs` | Os ajustes, o backup e a restauração |
| `src/App.cs` | Tela, instalador, desinstalador e atualizador |
| `src/ui.xaml` | Visual da janela (WPF) |
| `versao.txt` | Versão publicada e o hash do `.exe`, lidos pelo atualizador |

Para adicionar um ajuste, basta uma entrada nova em `Engine.Tweaks`: a tela, o status e o desfazer funcionam sozinhos.

## Licença

[MIT](LICENSE)
