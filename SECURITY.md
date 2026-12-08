# Segurança

## Escopo

As correções se concentram na versão mais recente do código na branch `main`. Não há garantia de manutenção de versões anteriores.

O Aurora Dock executa atalhos escolhidos pelo usuário, observa eventos globais de teclado e mouse e pode ocultar a barra principal do Windows. Ele funciona com permissões do usuário atual e não exige execução como administrador.

## Relatar uma vulnerabilidade

Se a opção **Report a vulnerability** estiver disponível na aba **Security** do GitHub, use o canal privado. Não publique credenciais, provas de conceito exploráveis ou dados pessoais em issues públicas.

Se esse canal não estiver disponível, abra uma issue pedindo um meio privado de contato, sem detalhes da falha. Não há prazo garantido de resposta.

Inclua a versão, o Windows utilizado, impacto e passos de reprodução no canal privado. Remova nomes de usuário, caminhos pessoais e conteúdo de atalhos dos arquivos enviados.

## Dados locais

Preferências, backups, estado de recuperação e logs ficam em `%LOCALAPPDATA%\AuroraDock`. A aplicação não implementa telemetria ou atualização automática. Atalhos de sites e aplicativos abertos podem acessar a rede por conta própria.

Os executáveis gerados pelo projeto não possuem assinatura digital. Compile a partir de uma revisão confiável quando precisar verificar a origem do binário.
