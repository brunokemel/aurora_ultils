# Aurora Dock

Dock nativo e personalizável para Windows 10/11, desenvolvido em C# e WPF. Reúne aplicativos, pastas, janelas abertas e widgets em uma interface compacta com temas claro e escuro.

[![Build e verificação](https://github.com/brunokemel/aurora_ultils/actions/workflows/build.yml/badge.svg)](https://github.com/brunokemel/aurora_ultils/actions/workflows/build.yml)
[![Licença MIT](https://img.shields.io/badge/license-MIT-blue.svg)](LICENSE)

**Versão atual: 2.5.1.** Projeto comunitário sob a [licença MIT](LICENSE).

## Upgrades desta atualização

- **Ícones estáveis:** correção de ícones que desapareciam após reconstruir a doca ou alternar tema e tamanho.
- **Downloads atualizados:** executável e pacote ZIP sincronizados pelo script de compilação.
- **Botão direito:** recentes, projetos e tarefas publicados pelo próprio aplicativo nas Jump Lists do Windows, incluindo o VS Code.
- **Mouse sobre o ícone:** prévias das janelas abertas, com seleção, paginação e botão para fechar. O fechamento preserva avisos de documentos não salvos.
- **Clique:** abre o aplicativo quando fechado, alterna para uma janela aberta, minimiza a janela ativa ou restaura uma janela minimizada.
- **Botão do meio:** solicita outra janela ou instância, conforme o suporte do aplicativo.
- **Atalhos fixados:** arquivos `.lnk` passam a reconhecer as janelas do executável correspondente.

Recentes e tarefas dependem dos dados publicados por cada aplicativo. Janelas sem imagem disponível exibem o título e os controles.

## Download

Baixe o [pacote pronto para executar](Download/AuroraDock-Windows.zip?raw=true), extraia em uma pasta permanente e abra `AuroraDock.exe`. Não é necessário compilar.

Arquivos individuais: [AuroraDock.exe](Download/AuroraDock.exe?raw=true), [AuroraDock.exe.config](Download/AuroraDock.exe.config?raw=true) e [ícone](Download/AuroraDock.ico?raw=true). Mantenha o executável e a configuração juntos na mesma pasta. Os arquivos desta atualização ficam em [`Download/`](Download/).

Requer Windows 10/11 e .NET Framework 4.8. Os executáveis não possuem assinatura digital.

## Recursos

- Ambientes Trabalho, Estudo e Pessoal com atalhos independentes.
- Aplicativos, pastas e arquivos por seleção ou arrastar e soltar.
- Identificação de janelas abertas e alternância entre instâncias.
- Ampliação dos ícones, animações por molas e superfície translúcida em WPF.
- Tema claro/escuro, opacidade, tamanho, paleta e cor HEX personalizáveis.
- Relógio, Pomodoro, bateria e controle do volume principal do Windows.
- Revelação por Alt duplo ou pelo indicador inferior; pausa com Ctrl + Alt + D.
- Substituição temporária da barra principal, com restauração ao sair e processo guardião de recuperação.
- Preferências locais, sem telemetria ou serviços de internet próprios.

## Requisitos

| Item | Requisito |
| --- | --- |
| Sistema | Windows 10 ou Windows 11 |
| Runtime | .NET Framework 4.8 com WPF |
| Compilação | Windows PowerShell 5.1 e compilador C# do .NET Framework |
| Permissões | Usuário comum; não exige administrador |
| Dependências externas | Nenhum pacote NuGet, Node.js ou Python |

A interface e a integração de shell exigem uma sessão gráfica do Windows. Linux e macOS não são suportados.

## Começar pelo código-fonte

```powershell
git clone https://github.com/brunokemel/aurora_ultils.git
cd aurora_ultils
powershell.exe -NoProfile -ExecutionPolicy Bypass -File .\build.ps1 -Test
.\"Iniciar Aurora.cmd"
```

O inicializador compila o projeto se `bin\AuroraDock.exe` ainda não existir. Para recompilar após alterações, execute `build.ps1` explicitamente.

**Na primeira execução normal, o Aurora habilita o início com o Windows.** Para desativar, abra **Personalizar > Sistema**, desmarque a opção e aplique. A aplicação também pode ocultar a barra principal durante o uso; consulte a recuperação abaixo.

## Usar um pacote

Se houver uma versão publicada em [Releases](https://github.com/brunokemel/aurora_ultils/releases), baixe `AuroraDock-Windows.zip`, extraia em uma pasta permanente e execute **Iniciar Aurora.cmd**. O workflow também disponibiliza o ZIP como artefato de cada execução aprovada; ele não cria Releases automaticamente.

Mantenha `AuroraDock.exe` e `AuroraDock.exe.config` juntos em `bin/`. Os executáveis não possuem assinatura digital.

## Controles principais

| Ação | Controle |
| --- | --- |
| Revelar ou recolher sobre aplicativos | Dois toques rápidos em Alt |
| Ativar ou pausar | Ctrl + Alt + D ou ícone da bandeja |
| Abrir ajustes | Menu de três pontos > Personalizar |
| Trocar ambiente | Seletor ou roda do mouse sobre a doca |
| Percorrer uma lista extensa | Ctrl + roda do mouse |
| Abrir outra instância | Botão do meio no ícone, quando permitido |
| Abrir, alternar, minimizar ou restaurar | Clique no ícone, conforme o estado da janela |
| Selecionar ou fechar uma janela | Passe o mouse sobre o ícone e use a prévia |
| Ver recentes, projetos e tarefas publicados | Botão direito no ícone |
| Ajustar volume | Passe o mouse sobre o ícone de som |
| Mostrar área de trabalho | Botão na extremidade direita |

No desktop, a doca permanece aberta. Sobre aplicativos, recolhe para um indicador inferior e pode ser revelada temporariamente. Os ajustes, atalhos e detalhes de comportamento estão no [guia de uso](docs/USAGE.md).

Os menus leem recentes do Windows quando o aplicativo publica uma identidade AppUserModelID. Projetos e tarefas vêm dos atalhos que o aplicativo publica nas Jump Lists locais, incluindo o VS Code. Aplicativos sem esses dados exibem apenas os comandos da doca. As prévias usam DWM; janelas protegidas ou sem imagem disponível mantêm o título e os controles. O botão de fechar solicita o fechamento normal, permitindo avisos de documentos não salvos. Abrir outra instância depende do comportamento do aplicativo.

## Compilar, testar e empacotar

Execute na raiz do projeto:

```powershell
# Apenas compilar
powershell.exe -NoProfile -ExecutionPolicy Bypass -File .\build.ps1

# Compilar e executar verificações isoladas
powershell.exe -NoProfile -ExecutionPolicy Bypass -File .\build.ps1 -Test

# Verificar e criar pacote para distribuição
powershell.exe -NoProfile -ExecutionPolicy Bypass -File .\build.ps1 -Test -Package

# Compilar em outra pasta enquanto a versão instalada está aberta
powershell.exe -NoProfile -ExecutionPolicy Bypass -File .\build.ps1 -Test -Package -OutputDirectory artifacts\candidate-bin
```

| Saída | Conteúdo |
| --- | --- |
| `bin/` | Executável, configuração do runtime e ícone gerado |
| `artifacts/verification.txt` | Resultado das verificações; sucesso termina com `RESULT OK` |
| `artifacts/*.png` | Prévias renderizadas da interface |
| `release/AuroraDock-Windows.zip` | Aplicativo, fontes, licença e documentação |

Os testes internos verificam configuração, recuperação, Pomodoro, animações, temas, entrada e políticas de visibilidade. Usam dados isolados em `artifacts/`; a integração de shell é simulada. Não habilitam início automático nem alteram a barra original.

O [GitHub Actions](https://github.com/brunokemel/aurora_ultils/actions) executa build, verificações e pacote no Windows. A automação não substitui testes manuais de foco, mouse, áudio, múltiplos monitores e recuperação da barra. O teste nativo de shell está no [guia de uso](docs/USAGE.md) e altera temporariamente a barra: execute-o somente no desktop normal, com o Aurora fechado.

## Dados, recuperação e remoção

Os arquivos locais ficam em `%LOCALAPPDATA%\AuroraDock`:

- `settings.xml`: preferências e atalhos; `.bak`: backup da gravação anterior.
- `settings.xml.recovery-*`: cópias preservadas após falha de leitura.
- `taskbar-session.xml`: estado temporário usado na recuperação da barra.
- `error.log`: diagnóstico de erros.

Se precisar recuperar a barra, use **Restaurar barra do Windows.cmd** ou **Restaurar barra original** no menu da aplicação. A restauração depende do Explorer estar disponível na mesma sessão.

Para remover: desative o início com Windows nos ajustes, aplique, encerre pela bandeja e exclua a pasta do aplicativo. A exclusão de `%LOCALAPPDATA%\AuroraDock` também remove suas preferências.

## Limitações conhecidas

- Substitui somente a barra principal; não hospeda ícones da bandeja de outros aplicativos. O menu permite revelar a barra original por 15 segundos.
- O material translúcido atual usa WPF e não aplica blur real ou Acrylic.
- Atalhos `.lnk` e aplicativos empacotados podem aparecer separados dos ícones fixados.
- Restrições do Windows podem impedir a ativação de janelas elevadas ou o registro do atalho global.
- Não inclui clima, cotações, atualização automática ou instalador.
- Fluidez, DPI, foco e recuperação em situações reais exigem validação no equipamento utilizado.

## Documentação e contribuição

- [Guia de uso e validação manual](docs/USAGE.md)
- [Arquitetura e mapa do código](docs/ARCHITECTURE.md)
- [Como contribuir](CONTRIBUTING.md)
- [Política de segurança](SECURITY.md)
- [Histórico de alterações](CHANGELOG.md)
- [Relatar problema ou sugerir melhoria](https://github.com/brunokemel/aurora_ultils/issues)

## Licença

Distribuído sob a [MIT](LICENSE). O texto da licença deve acompanhar cópias e distribuições do software.
