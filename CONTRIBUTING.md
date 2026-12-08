# Como contribuir

Contribuições de código, documentação, acessibilidade e relatos de problemas são bem-vindas.

## Preparar o ambiente

1. Faça um fork e clone o repositório.
2. Use Windows 10/11, .NET Framework 4.8 e Windows PowerShell 5.1.
3. Crie uma branch: `git switch -c melhoria/descricao-curta`.
4. Compile e verifique:

```powershell
powershell.exe -NoProfile -ExecutionPolicy Bypass -File .\build.ps1 -Test
```

Não é necessário instalar Node.js, Python, Visual Studio ou pacotes NuGet. O build usa o compilador do .NET Framework.

## Alterar código

- Consulte [a arquitetura](docs/ARCHITECTURE.md) antes de mudar o ciclo de vida da doca.
- Preserve compatibilidade com o compilador C# do .NET Framework usado pelo script. Evite sintaxe que exija SDK moderno.
- Faça alterações pequenas e relacionadas ao problema proposto.
- Comente intenção, restrições do Windows, recursos nativos e regras de recuperação. Evite comentários que apenas repitam instruções.
- Libere hooks, handles, callbacks, timers e objetos COM no encerramento e na pausa, conforme o ciclo de vida de cada recurso.
- Preserve a restauração da barra original e o isolamento dos testes. Não use preferências pessoais em fixtures.
- Para regressões, acrescente verificações aos testes internos em `src/Verification.cs`, `src/ShellTests.cs` ou `src/UxTests.cs`.
- Atualize documentação quando mudar comandos, preferências ou comportamento público.

## Validar

Execute `build.ps1 -Test -Package`. O relatório deve terminar com `RESULT OK`; confira também o conteúdo do ZIP.

Mudanças visuais exigem inspeção das imagens em `artifacts/` e interação no desktop normal. Mudanças de shell, volume ou entrada global exigem validação manual conforme [o guia](docs/USAGE.md). Testes simulados não substituem essa conferência.

## Abrir pull request

Descreva o problema, o comportamento resultante, os testes executados e as limitações restantes. Para mudanças visuais, inclua capturas sem dados pessoais.

Não envie `bin/`, `release/`, `artifacts/`, arquivos de preferências, logs ou credenciais. As contribuições são distribuídas sob a [licença MIT](LICENSE) do projeto.

Discussões devem ser respeitosas, focadas no problema e abertas a pessoas com diferentes níveis de experiência.
