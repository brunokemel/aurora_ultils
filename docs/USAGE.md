# Aurora Dock 2.5.1

Dock nativo para Windows. Inclui visual minimalista, vidro translúcido, ampliação dos ícones e ambientes com atalhos independentes. Pode substituir temporariamente a barra principal do Windows.

## Abrir

Clique duas vezes em **Iniciar Aurora.cmd**, na raiz do projeto ou do pacote. Se necessário, o inicializador compila o código. O executável fica em `bin\AuroraDock.exe`.

Na primeira abertura normal, o Aurora habilita sua inicialização no login do usuário. Para desativar, abra **Sistema**, desmarque **Iniciar Aurora Dock ao entrar no Windows** e clique em **Aplicar alterações**. Não exige administrador.

Mantenha o executável e `AuroraDock.exe.config` juntos em uma pasta permanente. Se mover o programa, abra-o uma vez no novo local para atualizar o caminho da inicialização.

Requisitos: Windows 10/11 com .NET Framework 4.8. Não precisa de Node, Python ou SDK .NET para executar. O executável local não possui assinatura digital.

## Personalizar

- Dois toques rápidos em **Alt** revelam ou recolhem a doca sobre aplicativos. No desktop ela permanece fixa. Ao revelar pelo teclado, há dois segundos para alcançar os controles com o mouse. O gesto observa o teclado sem consumir teclas; combinações como Alt+Tab, Alt+F4 e AltGr não contam.
- Abra **Personalizar** no menu de três pontos ou **Configurações...** no menu do ícone na bandeja. **Ctrl + Alt + D** agora ativa ou pausa a doca. Se outro programa já usar esse atalho, use a bandeja ou o interruptor dos ajustes.
- Troque entre **Trabalho**, **Estudo** e **Pessoal** pelo seletor ou pela roda do mouse sobre o dock.
- Adicione aplicativos, atalhos e pastas pela aba **Aplicativos**, pelo botão **+** ou arrastando arquivos para o dock. As listas são salvas imediatamente.
- Reordene ou remova atalhos pela lista ou pelo botão direito sobre um ícone.
- Ajuste tamanho, opacidade, tema claro/escuro, ampliação, ocultação automática, nome e cor de cada ambiente. Clique em **Aplicar alterações** para salvar esses ajustes.
- Use **Ctrl + roda do mouse** para percorrer os ícones quando a lista ultrapassar o espaço disponível.
- Clique em um aplicativo aberto para trazer sua janela à frente. Se houver várias janelas do mesmo executável, escolha no menu. O botão do meio abre outra instância quando o aplicativo permitir.
- O modo minimalista reúne Pomodoro, energia, ambientes, aplicativos e ações do sistema no menu de três pontos. Desative-o em **Aparência** para expandir os controles.
- Os botões à esquerda abrem **Iniciar** e **Busca**. O botão de som abre os controles rápidos do Windows. O menu também oferece notificações, visão de tarefas e área de trabalho.

## Ativar e pausar

Clique com o botão esquerdo no ícone do Aurora na bandeja, use **Ctrl + Alt + D** ou altere **Doca Ativa: Ligado / Desligado**, no topo dos ajustes. A bandeja permanece registrada enquanto o processo estiver aberto; o Windows controla se o ícone aparece diretamente ou na área de ícones ocultos.

Ao pausar, a barra original é restaurada imediatamente, o Pomodoro é pausado e o polling é cancelado. A doca recolhe com uma mola e, ao terminar, remove o callback de renderização e oculta a janela. Ao reativar, o tempo restante do Pomodoro é preservado. Pausar é um estado da sessão; uma nova execução abre a doca ativa.

O menu da bandeja oferece **Ativar/Desativar Doca**, **Configurações...**, **Reiniciar Doca** e **Sair**. Reiniciar recalcula posição, monitor principal, DPI e vidro, sem apagar preferências. **Sistema** mantém a opção de iniciar com o Windows.

## Visual e movimento

- Cápsula com raio de 20 unidades WPF e distância inferior de 10 unidades, ajustadas pelo DPI.
- Material translúcido renderizado inteiramente em WPF, com gradiente escuro/claro e aro especular. O HWND separado de blur foi removido porque o vazamento persistiu no desktop real. Esta versão não aplica blur real. A pílula usa um único clip arredondado e a janela WPF recebe SetWindowRgn sincronizado com o DPI. Não há sombra externa, AccentState ou Acrylic. Window.Background permanece #00000000.
- Molas amortecidas em `CompositionTarget.Rendering`, com relógio `Stopwatch`, limite de 50 ms por frame e subpassos estáveis. Somente transforms são alterados por frame; o motor remove sua assinatura quando atinge repouso.
- Ampliação sutil ajustada ao espaço interno (até 1,18×), ancorada na base, com influência de 2,5 posições vizinhas, deslocamento lateral, pressão de clique e pulo ao abrir. Aro neutro de 1,5 unidade com cantos arredondados acompanha o ícone. Escala e impulso são limitados a cada frame para permanecerem dentro da pílula, inclusive durante ultrapassagens das molas. A pílula tem altura de tamanho do ícone + 28 unidades WPF, com mais espaço entre os ícones.
- Tooltip único com fade, deslocamento vertical e interpolação horizontal.
- **Aparência > Widgets com cores vivas** alterna gradientes e vidro fumê. Relógio, foco e energia usam números tabulares. Não foram adicionados serviços ou widgets de CPU, rede, clima ou cotações.
- Ajustes sólidos e tokens semânticos de tema em `src/Theme.xaml`. A troca de tema atualiza os recursos existentes; **Aplicar alterações** persiste a escolha.

A física usa CPU; os transforms aproveitam a composição do WPF conforme o hardware. FPS, latência efetiva e consumo precisam de avaliação no desktop real. A entrada usa animações WPF de TranslateTransform.Y e Opacity, 120 ms com QuarticEase/EaseOut. A composição usa aceleração de hardware quando disponível; drivers e o modo de renderização do Windows podem impor fallback. Referências: [renderização por frame no WPF](https://learn.microsoft.com/en-us/dotnet/desktop/wpf/graphics-multimedia/how-to-render-on-a-per-frame-interval-using-compositiontarget), [API de composição do Windows](https://learn.microsoft.com/en-us/windows/win32/dwm/setwindowcompositionattribute).

## Widgets

- **Relógio:** sem tooltip, com hover neutro discreto; hora e data locais; clique para abrir calendário e notificações do Windows.
- **Pomodoro:** clique para iniciar/pausar. Botão direito para reiniciar. Duração de 1 a 120 minutos nas configurações. Ao terminar, emite som e aviso na bandeja; o Windows pode suprimir notificações conforme suas preferências.
- **Energia:** bateria ou indicação de alimentação pela tomada, conforme o equipamento. Clique para abrir as configurações de energia.

Esta versão inclui esses três widgets. Clima, cotações e outros widgets da referência não estão implementados.

## Comportamento e dados

Por padrão, a doca fica aberta e fixa somente quando o desktop (Progman/WorkerW) está em foco. Com qualquer aplicativo em uso, normal, maximizado ou fullscreen, ela recolhe para o LED inferior. Somente passar no LED ou tocar Alt duas vezes a revela temporariamente sobre o aplicativo. Sair com o mouse inicia o recolhimento após 2 segundos em fullscreen, ou 300 ms nos demais aplicativos; menus e o regulador de volume mantêm a doca aberta durante a interação. A personalização não bloqueia o recolhimento, mesmo ativa. Eventos de foco atualizam a política sem esperar pelo polling. O foco temporário da própria doca ou da bandeja preserva o contexto anterior. A ocultação automática não registra AppBar nem reserva espaço. A atualização ativa essa política uma vez, preservando escolhas posteriores. As barras dos monitores secundários não são substituídas.

No menu de três pontos, **Bandeja original do Windows · 15 s** revela a barra nativa e esconde temporariamente o dock para permitir acesso aos ícones de outros programas. Esses ícones não são hospedados pelo Aurora.

Ao sair, o Aurora restaura a visibilidade e as preferências anteriores da barra. Um processo guardião separado acompanha a execução e tenta restaurá-la também após encerramento forçado. O estado temporário fica em `taskbar-session.xml` na pasta de dados. Se a substituição falhar, o Aurora tenta desfazer as alterações e desativa essa opção.

Para restaurar imediatamente, use **Restaurar barra original**, no menu ou em **Sistema**, ou execute **Restaurar barra do Windows.cmd**. O comando de emergência também solicita ao dock aberto que desative a substituição. Se o Explorer não estiver acessível na área de trabalho atual, a substituição é recusada com um diagnóstico.

Com aplicativos em uso, o LED branco translúcido de 132 × 5 unidades WPF permanece no centro da borda inferior, com contorno discreto e cantos de 2,5. MouseEnter e um hook de mouse leve abrem a doca na região do LED, com tolerância pequena de 16 unidades WPF para cada lado e 12 acima, ajustadas ao DPI. Não é preciso encostar no limite da tela. Não há delay ou polling na abertura. A entrada dura 120 ms, com QuarticEase/EaseOut. O menu dos três pontos sobrepõe a doca, alinhado à direita e acima da sua borda inferior; não empurra o layout nem reserva espaço. Fecha por clique externo ou Esc. Os nomes dos aplicativos usam outro Popup, sempre acima da pílula com 8 unidades de folga; essa sobreposição não se aplica aos nomes.

Passar no ícone de volume abre o regulador do volume geral da saída padrão do Windows. O slider é vertical, com 150 unidades WPF de percurso, e controla IAudioEndpointVolume via CoreAudio, com mute e leitura externa a cada 200 ms somente enquanto o popup está aberto. Mudanças de dispositivo padrão são reconhecidas; todos os objetos COM são liberados ao fechar. Arrastar o slider suspende a leitura para não disputar com o ponteiro. O popup não captura o mouse ao abrir por hover; só o thumb captura durante o arrasto. Uma zona contínua entre ícone e popup, com tolerância lateral, mantém a interação durante o trajeto. O popup fecha após 300 ms fora dessa zona, sem fechar durante o arrasto ou ao transferir foco para seus controles. Sem saída de áudio, o popup informa indisponibilidade. Clicar no ícone continua abrindo os controles rápidos do Windows.

O botão na extremidade direita tem tooltip Mostrar Área de Trabalho e envia Win+D via SendInput. O Windows controla a alternância minimizar/restaurar. A doca usa WS_EX_TOOLWINDOW e trata minimização para permanecer disponível.

Janelas abertas são consultadas a cada dois segundos. O Windows pode restringir a ativação ou identificação de alguns aplicativos, especialmente os executados como administrador. Atalhos `.lnk` e aplicativos empacotados podem aparecer separadamente dos ícones fixados, pois o agrupamento usa o caminho do executável.

Preferências em `%LOCALAPPDATA%\AuroraDock\settings.xml`, com backup `.bak`. Arquivos XML inválidos são preservados em uma cópia `.recovery-*` antes de carregar os padrões. Erros inesperados ficam em `error.log` nessa pasta.

A inicialização usa somente a entrada `AuroraDock` em `HKEY_CURRENT_USER\Software\Microsoft\Windows\CurrentVersion\Run`, conforme a [documentação do Windows](https://learn.microsoft.com/en-us/windows/win32/setupapi/run-and-runonce-registry-keys). A alteração pode ser impedida por políticas do computador. Desativar a entrada pelo Gerenciador de Tarefas também pode impedir o início no login.

O Aurora não envia telemetria e não depende de serviços de internet. Atalhos de sites abrem o navegador quando clicados.

## Compilar e verificar

No PowerShell, na pasta do projeto:

```powershell
powershell.exe -NoProfile -ExecutionPolicy Bypass -File .\build.ps1 -Test
```

O script usa o compilador C# e as bibliotecas WPF do .NET Framework instalados no Windows, sem downloads. Gera o executável em `bin`, o relatório `artifacts\verification.txt` e prévias PNG do dock e das quatro abas de configuração.

Para compilar, verificar e gerar também `release\AuroraDock-Windows.zip`, execute `powershell.exe -NoProfile -ExecutionPolicy Bypass -File .\build.ps1 -Test -Package`. O pacote inclui executável, fontes, instruções, inicializador e comando de restauração.

Os 206 testes usam dados isolados em `artifacts`. Verificam configuração, recuperação, cronômetro, integração Win32, atalhos, perfis, recolhimento, menus e renderização WPF. O ciclo de substituição, falha parcial, pausa e proteção de recuperação usa uma plataforma simulada. Também são verificados estabilidade e repouso das molas, persistência do estilo de widgets e contraste dos tokens de texto nos dois temas (mínimos 4,96:1 escuro e 4,77:1 claro). Não alteram a inicialização, não abrem os atalhos e não modificam a barra original.

Para verificar a integração real, feche o Aurora e execute no desktop normal do Windows:

```powershell
$processo = Start-Process -FilePath .\bin\AuroraDock.exe -ArgumentList '--shell-smoke-test --data-dir artifacts\native-check' -PassThru -Wait
$processo.ExitCode
Get-Content .\artifacts\native-check\shell-integration.txt -Encoding UTF8
```

Esse teste oculta e restaura a barra, verifica a reserva de espaço e encerra à força um processo isolado para verificar o guardião. Não modifica a inicialização automática. O relatório termina em `RESULT OK` quando passa. Se falhar, consulte `artifacts\native-check\error.log`.

Também são verificados o gesto Alt duplo (incluindo combinações, repetição, entrada injetada e tempo limite), migração da ocultação automática, ausência de tooltip no relógio, ícones contidos e separados durante zoom/pulo nos tamanhos 30/36/58 e nos dois temas, e reserva de espaço zero.


## Checklist no desktop real

1. Percorra os ícones rapidamente: verificar ampliação, deslocamento dos vizinhos e ausência de cortes nas extremidades.
2. Pressione, solte e abra um aplicativo: verificar pressão, pulo, indicador e tooltip sem saltos.
3. Nos ajustes, alterne claro/escuro e vidro/cores vivas; confira campos, checkboxes, sliders, menus e textos selecionados.
4. Pause por atalho, bandeja e interruptor: confirmar barra original disponível e ausência de atualização dos widgets. Reative e confira o Pomodoro.
5. Use **Reiniciar Doca**, altere DPI/resolução e confira a posição. Saia e confirme a restauração da barra.
6. Execute o teste nativo acima para validar recuperação após encerramento forçado. Compare CPU em repouso/pausa e fluidez no monitor utilizado.

## Remover

Desative a inicialização em **Sistema** e aplique. Encerre o Aurora pelo menu da bandeja e exclua sua pasta. Para remover também as preferências, exclua `%LOCALAPPDATA%\AuroraDock`.

Para compilar enquanto a versão antiga está aberta, use `powershell.exe -NoProfile -ExecutionPolicy Bypass -File .\build.ps1 -Test -Package -OutputDirectory artifacts\candidate-bin`. O pacote gerado contém a versão nova; feche a antiga antes de substituir os arquivos de `bin`. A interação com menus, o controle de volume e o gesto global precisam de conferência no desktop real.

A versão 2.4 verifica desktop versus aplicativos, LED, nomes acima da pílula, menu sobreposto, limites do zoom na altura menor e controle de volume com um controlador simulado. A leitura real do CoreAudio também foi conferida sem alterar volume/mute. Regiões HWND são verificadas a 100/125/150/200%. A escrita de volume real, os popups e o comportamento de foco precisam de conferência na sessão normal.

A versão 2.4.1 inclui verificações do template vertical (volume maior desloca o thumb para cima), corredor de hover, arrasto fora do popup, ampliação pequena do LED em DPI100/200% e espera de dois segundos em fullscreen.

A versão 2.4.2 corrige recolhimento preso após interações: na versão 2.4.2, ajustes só bloqueavam a saída quando ativos; a versão 2.5 remove esse bloqueio completamente; menus fechados são removidos da lista; hover/captura do volume são confirmados pelo cursor e botão físico. O prazo de saída é preservado em reinícios do timer e conferido também pelo ciclo periódico de visibilidade. A política de fullscreen anterior é preservada enquanto o foco está na própria doca. A regressão executa 100 ciclos com ajustes inativos, Reveal repetido e timer interrompido.

Na versão 2.5, menu e personalização são janelas utilitárias sem ícone na barra de tarefas. A janela de personalização e diálogos próprios contam como aplicativos para a política de ocultação; somente a própria doca preserva o contexto de desktop anterior. A janela de ajustes continua podendo receber foco e texto normalmente.

Em Personalizar > Aparência > Cor da doca, escolha entre 12 sugestões, abra Paleta completa para o seletor nativo de todas as cores ou digite HEX no formato #RRGGBB (também aceita sem #). Há prévia, controle pela opacidade existente e opção Seguir tema para restaurar a cor automática. Aplicar alterações salva a escolha em settings.xml. HEX inválido é recusado sem alterar preferências. Cores claras usam texto escuro; cores escuras usam texto claro na doca, preservando o tema dos ajustes. Os testes verificam persistência, validação e estilos Win32 que removem o ícone da taskbar sem desabilitar digitação.
