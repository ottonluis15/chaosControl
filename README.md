# Chaos Control 2.1.0

Aplicativo de controle financeiro pessoal em JavaScript, com interface em português e armazenamento offline. O Windows tem instalador próprio. No Android, a mesma interface roda em um aplicativo Capacitor. A versão web instalável (PWA) também atende iPhone, Android e desktop.

## Integração com o Rottontina

Em **Configurações → Rottontina → Escolher pasta**, selecione a mesma pasta nos dois aplicativos. No Android, prefira a raiz **Integração Rottontina** do seletor do sistema. Cada aplicativo guarda sua própria permissão. Um provedor sem suporte à substituição atômica gera um aviso.

O Chaos Control publica seu resumo ao abrir, após gravações financeiras e ao receber `chaoscontrol://sync`. Ao voltar à janela, lê o resumo do Rottontina. A Visão geral mostra a meta, o valor reservado e os indicadores pessoais. **Desconectar pasta** preserva os arquivos. O backup JSON completo continua disponível em **Importar e exportar**. Consulte o [contrato v1](docs/CONTRATO-INTEGRACAO.md).

## Instalar no Windows

Execute `dist/2.1.0/ChaosControl-Setup-2.1.0-x64.exe`. Para distribuir, envie esse instalador. O usuário final pode abrir o Chaos Control pelo menu Iniciar sem instalar Node.js.

Na primeira abertura no Windows, o aplicativo procura o banco da versão anterior em `%LOCALAPPDATA%\ChaosControl\financeiro.sqlite3`. Se o encontrar, lê os registros e valida a cópia antes de salvá-la no novo perfil. O arquivo original é preservado. O backup JSON da versão 1.7.1 também pode ser restaurado em **Importar e exportar → Restaurar JSON**.

## Instalar no celular

### Android com APK

Para gerar um APK de teste no GitHub, envie o projeto ao seu repositório e abra **Actions → Gerar APK de teste → Run workflow**. Ao concluir, baixe o artefato **ChaosControl-Android**, extraia `app-debug.apk` e abra o arquivo no aparelho. Depois da instalação, o app funciona offline desde a primeira abertura.

Para compilar no Windows, use Node.js 24, JDK 21 e Android SDK 35. Na raiz do projeto, execute os comandos abaixo.

```powershell
npm ci
npm run android:sync
.\android\gradlew.bat -p android assembleDebug
```

O APK fica em `android/app/build/outputs/apk/debug/app-debug.apk`. Para abrir o projeto no Android Studio, execute `npm run android:open`. Para distribuir atualizações contínuas ou publicar em loja, gere e assine a versão de release com a sua chave.

### iPhone ou Android pela tela inicial

Hospede o conteúdo de `www/` em um endereço HTTPS. O pacote `ChaosControl-PWA-2.1.0.zip` também contém esses arquivos na raiz. No iPhone, abra o endereço no Safari e escolha **Compartilhar → Adicionar à Tela de Início**. No Android, abra no Chrome e escolha **Instalar aplicativo** ou **Adicionar à tela inicial**. Abra o app instalado uma vez com internet para preparar o uso offline. Mantenha o mesmo endereço para voltar ao mesmo perfil.

## Usar e transferir os dados

- Toque no **+** para cadastrar um ganho ou gasto. Arraste-o para mudar a posição. Em **Configurações**, você pode restaurar o canto inferior direito.
- Consulte o mês na **Visão geral**, no **Extrato de contas** ou em **Despesas por categoria**. **Buscar lançamentos** combina filtros de data, conta, valor, situação, documento e tags.
- Registre contas pendentes em **A pagar e receber**. Dar baixa confirma o lançamento na data atual e preserva o vencimento original no backup.
- Em **Caixinhas**, um depósito reserva parte do saldo disponível e uma retirada libera o valor. Transferir entre contas aparece nos dois extratos e conserva o saldo geral.
- Para levar tudo do computador ao celular, exporte o **JSON** no primeiro aparelho, transfira o arquivo e restaure no segundo. Cada instalação mantém o próprio saldo e histórico local. A restauração pede confirmação e substitui o perfil de destino.
- Use **XLSX** ou **CSV** para intercambiar movimentações. O cabeçalho aceita Data, Valor, Motivo e a coluna opcional Observação. No XLSX, cada aba usa o nome do mês em português. A prévia identifica registros duplicados e linhas inválidas antes da confirmação.

## Desenvolvimento e testes

```powershell
npm ci
npm run desktop
```

| Comando | Resultado |
| --- | --- |
| `npm start` | Abre um servidor de desenvolvimento em http://localhost:4173 |
| `npm run build` | Prepara a PWA, os ícones e o cache offline em `www/` |
| `npm test` | Testa moeda, datas, limites de reservas, transferências, backups e migração SQLite |
| `npm run test:interface` | Abre um perfil temporário de Chromium, testa formulários, toque, planilhas e recarga offline |
| `npm run dist:win` | Gera o instalador para Windows x64 |
| `npm run android:sync` | Atualiza o projeto Android com a interface e os módulos atuais |

Para o teste de interface com outro Chromium, configure `CHROME_PATH` com o caminho do executável. O script `build.ps1 -Test -Installer` também executa os testes de domínio e gera o instalador.

A pasta `app/` reúne a interface, as regras em centavos, a persistência transacional em IndexedDB e a leitura e gravação de planilhas. `desktop/` contém o ponto de entrada do Electron e o leitor do SQLite antigo. `android/` contém o projeto nativo e o seletor de destino para exportar arquivos.
