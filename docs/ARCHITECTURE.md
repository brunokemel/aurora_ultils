# Arquitetura

## Visão geral

Aurora Dock é um aplicativo desktop C# com WPF sobre .NET Framework 4.8. A interface é construída em código; `Theme.xaml` é um recurso embutido. Não há servidor, banco de dados ou pacotes NuGet.

O build compila os arquivos `src/*.cs` em um único executável com `csc.exe`. Arquivos novos nessa pasta entram automaticamente na compilação. Não há `.sln` ou `.csproj`; `build.ps1` define as referências e os recursos.

## Mapa do código

| Arquivo | Responsabilidade |
| --- | --- |
| `Program.cs` | Ponto de entrada STA, seleção de modo, instância única, tema e tratamento de falhas |
| `Verification.cs` | Parte de `Program` com verificações, teste nativo de shell e capturas WPF |
| `DockWindow.cs` | Construção da doca, atalhos, visibilidade, animação e coordenação dos serviços |
| `SettingsWindow.cs` | Editor de aparência, aplicativos, ambientes e sistema |
| `Models.cs` | Modelos serializáveis, normalização e configurações iniciais |
| `ConfigStore.cs` | Leitura, gravação, backup e recuperação das preferências XML |
| `FocusTimer.cs` | Estado e cálculo do Pomodoro, independente dos controles WPF |
| `Startup.cs` | Entrada de início automático em HKCU para o usuário atual |
| `Native.cs` | Interoperabilidade Win32, janelas, ícones, DPI e ações do sistema |
| `ShellIntegration.cs` | Substituição e restauração da barra, snapshot e guardião externo |
| `DesktopEvents.cs` | Eventos de foco e observação de mouse para visibilidade |
| `AltDoubleTap.cs` | Reconhecimento do gesto e hook de teclado |
| `SpringEngine.cs` | Integração das molas e assinatura de renderização durante movimento |
| `GlassMaterial.cs` | Superfície translúcida em WPF |
| `Theme.xaml`, `UiTheme.cs`, `TrayTheme.cs` | Recursos semânticos e aplicação de temas |
| `SystemVolume.cs`, `VolumeFlyout.cs` | CoreAudio, ciclo de vida COM e popup de volume |
| `WidgetSampler.cs` | Leitura de dados dos widgets fora da atualização visual |
| `ShellTests.cs`, `UxTests.cs` | Verificações de recuperação e comportamento visual |
| `App.config`, `app.manifest` | Runtime, permissões e compatibilidade do executável |

## Inicialização e encerramento

1. `Program.Main` interpreta os argumentos e seleciona o diretório de dados.
2. Modos de teste exigem `--data-dir` e retornam antes da inicialização normal.
3. O modo normal adquire um mutex por usuário, recupera sessões antigas e carrega preferências.
4. A aplicação carrega o tema, constrói a doca, atualiza a configuração de início automático e inicia o Dispatcher.
5. No encerramento normal, a doca libera recursos e restaura a barra original. Um processo guardião tenta restaurá-la caso o processo principal termine sem executar essa limpeza.

`Verification.cs` usa uma classe parcial para compartilhar os mesmos auxiliares de tema e diagnóstico do ponto de entrada. Os testes permanecem disponíveis no executável distribuído; não são executados no modo normal.

## Persistência

`DockConfig.Normalize` aplica limites e corrige valores ausentes antes de usar ou salvar dados. `ConfigStore` serializa em arquivo temporário e usa substituição com backup quando existe um destino. Falhas recuperáveis de leitura preservam uma cópia do XML e carregam padrões com aviso.

O diretório padrão é `%LOCALAPPDATA%\AuroraDock`; testes usam um diretório separado. Esses arquivos contêm caminhos e preferências pessoais e não devem entrar no Git.

## Integração com a barra

`TaskbarReplacement` coordena a plataforma de shell e o guardião por interfaces injetáveis. Os testes usam uma plataforma simulada para verificar falhas parciais e restauração sem alterar o Explorer.

O snapshot identifica o proprietário por PID, horário de início e token da sessão. O horário evita confundir um PID reutilizado; o token impede um guardião antigo de apagar o estado de uma sessão mais recente. Preserve essas verificações ao alterar a recuperação.

A política atual de ocultação não reserva espaço via AppBar. A bandeja de terceiros continua pertencendo ao Explorer.

## Interface e recursos

Controles WPF pertencem à thread do Dispatcher. O motor de molas limita o tempo integrado e cancela sua assinatura de `CompositionTarget.Rendering` quando chega ao repouso. Ao pausar, a doca coordena restauração da barra, suspensão do Pomodoro e cancelamento das atualizações.

Hooks devem continuar encaminhando eventos. Handles e objetos COM precisam ser liberados nos pontos de encerramento correspondentes. O popup de volume só consulta periodicamente o dispositivo enquanto está aberto.

## Verificação

Execute `build.ps1 -Test` para os testes internos e as prévias. Confira `RESULT OK` em `artifacts/verification.txt`. O script falha se o processo exceder 30 segundos ou retornar código diferente de zero.

O teste nativo de shell é separado e deve ocorrer no desktop normal, com Explorer acessível. Interação de mouse, foco, áudio real e múltiplos monitores também precisam de validação manual; veja [USAGE.md](USAGE.md).
