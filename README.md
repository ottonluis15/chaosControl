# Chaos Control 1.7.1

Controle financeiro pessoal para uma pessoa, em português do Brasil. O aplicativo abre com um banco vazio. Seus lançamentos, reservas e preferências ficam no perfil do Windows e funcionam offline.

## 1. Arquitetura e stack

O projeto usa **C# com WPF** para a interface e **SQLite** para os dados. A escolha aproveita o runtime do Windows, oferece controles de desktop com foco e navegação por teclado e permite distribuir um executável pequeno. O alvo desta versão é Windows 10 ou 11 com .NET Framework 4.8 ou superior.

A interface envia alterações à camada de dados. Dentro de uma transação SQLite, essa camada carrega o estado, aplica a operação, valida as regras de domínio e confirma a gravação. Se houver erro, o SQLite desfaz a operação. A cópia completa em memória favorece simplicidade e é adequada ao histórico financeiro de uma pessoa.

O leitor e o escritor de Excel usam as APIs locais de ZIP e XML do .NET para o formato Office Open XML. O aplicativo abre arquivos XLSX mesmo em computadores sem o Excel instalado.

### Estrutura e código por etapa

| Etapa | Arquivo | Responsabilidade |
|---|---|---|
| MVP | [src/App.cs](src/App.cs) | Inicialização em pt-BR, diretório de dados e instância única por sessão |
| MVP | [src/Domain/Finance.cs](src/Domain/Finance.cs) | Entidades tipadas, validação, centavos, saldos, depósitos e retiradas |
| MVP | [src/Data/Database.cs](src/Data/Database.cs) | Esquema SQLite, parâmetros SQL, leitura e gravação atômica |
| MVP | [src/UI/Shell.cs](src/UI/Shell.cs) | Janela, navegação, componentes compartilhados e paletas |
| MVP | [src/UI/Dashboard.cs](src/UI/Dashboard.cs) | Indicadores, gráficos, últimas movimentações e resumo das reservas |
| MVP | [src/UI/History.cs](src/UI/History.cs) | Anos, 12 meses, busca, ordenação e totais da seleção filtrada |
| Importação e exportação | [src/Exchange/Tables.cs](src/Exchange/Tables.cs) | CSV, prévia, duplicatas, JSON e substituição atômica dos arquivos |
| Importação e exportação | [src/Exchange/Workbook.cs](src/Exchange/Workbook.cs) | Abas mensais, células numéricas, texto e datas do Excel |
| Importação e exportação | [src/UI/ExchangePage.cs](src/UI/ExchangePage.cs) | Escolha do ano, confirmação da prévia e restauração do backup |
| Caixinhas e formulários | [src/UI/Forms.cs](src/UI/Forms.cs) | Cadastro e edição, depósitos, retiradas, histórico e configurações |
| Polimento | [src/UI/Styles.xaml](src/UI/Styles.xaml) | Estilos das tabelas, campos, botões e foco por teclado |
| Polimento | [src/UI/ChaosControl.ico](src/UI/ChaosControl.ico) | Ícone do aplicativo e do instalador |
| Testes | [tests/Tests.cs](tests/Tests.cs) | Casos de domínio, arquivos, persistência e interação com WPF |
| Distribuição | [build.ps1](build.ps1) | Compilação local, testes e geração do instalador |
| Distribuição | [installer/ChaosControl.nsi](installer/ChaosControl.nsi) | Instalação por usuário, atalho no menu Iniciar e desinstalação |

### Despesas mensais por categoria

Abra **Despesas por categoria** no menu. Escolha o mês e a conta para consultar o total e a participação de cada categoria. Clique em uma categoria para ver suas movimentações. O relatório inclui todas as despesas confirmadas e pendentes da seleção, inclusive investimentos. As preferências de exibição da Visão geral se aplicam apenas ao dashboard.

### Botão flutuante de nova movimentação

Clique ou toque no **+** para abrir o formulário. Arraste para mover o botão dentro da janela. A posição relativa é salva no SQLite do perfil ao soltar e se adapta ao tamanho da janela. Em **Configurações**, use **Restaurar canto inferior direito** para voltar à posição inicial.

### Buscar lançamentos

Clique na lupa do topo. Busque por descrição ou observação e combine os filtros. O botão ao lado do valor alterna o sinal. O número de documento e o ID usam correspondência exata. Para exigir várias tags, separe-as por vírgula. Os resultados mostram até 25 linhas por página. A engrenagem altera a ordenação.

A data final começa no último dia do mês atual. **Incluído a partir de** e **Incluído até** usam a data de cadastro ou importação. Registros antigos sem essa informação aparecem quando os filtros de inclusão estão em branco. O backup JSON preserva os novos campos.

### Extrato de contas

Selecione a conta e o mês no menu **Extrato de contas**. O saldo anterior acumula o histórico anterior ao mês. A busca e os chips filtram os lançamentos do mês tanto na lista quanto no resumo. A engrenagem da lista alterna o acumulado entre confirmado e projetado. O confirmado considera valores efetivados até hoje. O projetado inclui também os pendentes e futuros.

Use **Transferir entre contas** para registrar a saída e a entrada em uma única operação. A transferência entre contas é independente das reservas das caixinhas. No menu de três pontos de um lançamento confirmado é possível marcar ou desfazer a conciliação.

### Contas a pagar e receber

Escolha **A pagar** para saídas pendentes ou **A receber** para entradas pendentes. As setas avançam pelo período, o calendário muda a data de referência e a engrenagem junto ao calendário permite escolher semana (segunda a domingo), mês ou intervalo personalizado. O resumo considera todas as contas em aberto no período. A busca e os chips filtram a lista da aba ativa.

**Pendentes** inclui vencimentos até hoje. **Agendados** inclui vencimentos futuros. A baixa registra o pagamento ou recebimento hoje e preserva o vencimento original no banco e no backup JSON. A exportação CSV e a impressão usam os itens filtrados. Use Esc para sair da tela cheia.

### Personalizar a visão geral

Clique na engrenagem, escolha de uma a três colunas e marque os painéis que deseja ver. O checkbox do cabeçalho atua sobre os resultados do filtro. O contador inclui todos os painéis selecionados. **Salvar** aplica as escolhas e as grava no SQLite do perfil do Windows. Em janelas estreitas, a grade reduz as colunas para preservar a leitura.

Marque **Vinculado a investimento** no formulário de uma movimentação para controlar sua inclusão nos cálculos da visão geral.

### Visão geral mensal

Use as setas do mês na barra lateral. **Confirmado** acumula as movimentações confirmadas até hoje ou até o fim do mês consultado, o que vier primeiro. **Projetado** acumula todas até o fim desse mês. As caixas de seleção controlam o total da tabela. O disponível geral desconta as reservas das caixinhas.

Em **Contas a pagar**, use **Incluir despesa** para cadastrar uma saída pendente com data no mês escolhido. Ao pagar, abra a movimentação em modo de edição e altere a situação para **Confirmada**. Para criar uma conta, digite seu nome no campo **Conta** de um lançamento. Movimentações antigas usam **Conta principal** e o motivo como categoria quando não houver categoria informada.

Em **Cartões de crédito**, cadastre um apelido e selecione o cartão ao registrar uma compra. O card soma as despesas associadas pela data do lançamento. Os gráficos de resultado e de despesas alternam entre pizza e barras. O backup JSON inclui os cartões e os novos campos. A planilha continua usando o formato mensal de intercâmbio.

## 2. Modelo de dados

| Tabela | Colunas principais | Relação e significado |
|---|---|---|
| `movements` | `id` (PK), `day`, `cents`, `reason`, `note` | Um lançamento do caixa geral. O sinal dos centavos determina ganho ou gasto |
| `pockets` | `id` (PK), `name`, `goal`, `color` | Um objetivo de reserva. A meta em centavos é opcional |
| `transfers` | `id` (PK), `pocket` (FK), `day`, `cents` | Uma caixinha possui várias transferências. Depósito positivo e retirada negativa. A ordem de gravação preserva a sequência do histórico |
| `settings` | `id` (PK, valor 1), `version`, `theme` | Uma linha com a versão do formato e o tema |

Os identificadores das entidades financeiras são GUIDs. Datas de movimentação são dias de calendário armazenados como `aaaa-mm-dd`. Dinheiro é um inteiro de 64 bits em centavos. Os saldos são derivados dos lançamentos.

**Regra das caixinhas.** Saldo disponível = saldo total até hoje − valor reservado. Reservar R$ 50,00 de um saldo de R$ 138,00 deixa R$ 88,00 disponíveis. Retirar R$ 10,00 dessa caixinha aumenta o disponível para R$ 98,00. Nenhuma dessas transferências entra no gráfico de receitas e despesas.

Depósitos exigem saldo disponível suficiente. Retiradas exigem saldo na caixinha. Você pode registrar despesas reais mesmo que o disponível fique negativo. Excluir uma caixinha libera a reserva e apaga seu histórico após confirmação. A meta serve para acompanhar o progresso e pode ser ultrapassada.

O saldo atual considera lançamentos datados até hoje. Os resumos mensais e anuais incluem todos os lançamentos do período, inclusive datas futuras que você já registrou.

## 3. Plano de implementação executado

1. **MVP.** Implementar entidades, banco, formulários de ganho e gasto, dashboard e navegação por ano e mês.
2. **Importação e exportação.** Ler a planilha mensal, normalizar data e dinheiro, mostrar erros e duplicatas, confirmar o lote e gerar XLSX, CSV e backup JSON.
3. **Caixinhas.** Associar as transferências a objetivos, validar limites e exibir o efeito de cada reserva sobre o disponível.
4. **Polimento.** Finalizar os temas, navegação por teclado, layout para janelas estreitas, testes automatizados e instalador por usuário.

## 4. Instalar, executar e usar

**Com o instalador.** Extraia o ZIP e execute `ChaosControl-Setup-1.7.1.exe`. Siga o assistente e abra **Chaos Control** no menu Iniciar. A instalação em seu perfil dispensa acesso de administrador. O instalador desta edição não possui assinatura digital.

**Com o código-fonte.** Abra o PowerShell na pasta que contém `build.ps1` e execute os comandos abaixo. A compilação usa o compilador C# do .NET Framework e as bibliotecas do Windows.

```powershell
powershell -NoProfile -ExecutionPolicy Bypass -File .\build.ps1
.\dist\1.7.1\ChaosControl.exe
```

### Registrar e consultar

1. Clique em **Nova movimentação**, escolha **Ganho** ou **Gasto** e digite o valor positivo. Preencha a data e o motivo. A observação é opcional.
2. Em **Movimentações**, abra o ano e o mês. Clique no título de uma coluna para ordenar. A busca aceita motivo ou observação e recalcula os totais do rodapé. Clique em **Ativar modo de edição** e selecione uma linha. Para excluir, confira o motivo, a data e o valor, digite **EXCLUIR** e clique em **Confirmar exclusão**. Cada lançamento exige sua própria confirmação. Ao sair do mês, a tela volta ao modo de consulta.
3. Em **Caixinhas**, crie um objetivo e escolha a cor. Use **Depositar**, **Retirar** e **Histórico** para acompanhar as reservas.
4. Em **Configurações**, escolha **Claro** ou **Escuro**. O aplicativo restaura a escolha na próxima abertura.
5. Use Tab e Shift+Tab para mudar de controle, as setas na tabela, Enter ou Espaço para acionar botões e Esc para fechar um formulário. Cada mês no gráfico também abre a tabela correspondente. Arraste a alça da barra de rolagem ou clique no trilho para avançar ou recuar uma página.

### Migrar sua planilha

Abra **Importar e exportar → Escolher planilha**. O Excel deve ter abas com os nomes de Janeiro a Dezembro. Pode haver somente a aba Setembro. A primeira linha de dados da aba deve ser o cabeçalho. As colunas podem estar em outra ordem. O CSV aceita cabeçalho equivalente, codificação UTF-8 e separador ponto e vírgula, vírgula ou tabulação.

| Data | Valor | Motivo |
|---|---|---|
| 01/9 | -R$2,00 | Bala na Cantina |
| 19/9 | R$200,00 | Pé de meia |
| 19/9 | -R$60,00 | Headset |

Ao abrir esse exemplo, escolha o ano que deseja aplicar. A prévia terá R$ 200,00 de entradas e dois gastos que somam R$ 62,00. Após confirmar a importação, o saldo do mês será R$ 138,00 se esses forem os únicos lançamentos.

A quarta coluna, **Observação**, é opcional. Datas de texto sem ano usam o ano informado. Datas completas e datas numéricas reais do Excel preservam o ano gravado no arquivo, mesmo que a célula só mostre dia e mês. A prévia informa quando o mês de uma data diverge do nome da aba.

A prévia identifica a aba, a linha e o resultado. Apenas linhas marcadas como **Pronta** são confirmadas. A comparação usa data, valor com sinal e motivo, desconsiderando diferenças de maiúsculas e espaços repetidos. Uma observação diferente não distingue uma duplicata. Se duas compras realmente idênticas ocorreram, você pode cadastrar a segunda manualmente.

O XLSX exportado possui 12 abas, datas em `dd/m`, valores numéricos formatados em reais e a coluna **Observação**. O CSV exportado reúne o ano selecionado, inclui o ano em cada data e usa ponto e vírgula e vírgula decimal. Para abrir no Google Planilhas, importe o CSV com a localidade **Brasil** e o separador **ponto e vírgula**. No XLSX, a apresentação dos separadores segue a localidade do programa de planilhas.

### Backup e recuperação

Use **Salvar backup** para gerar uma cópia JSON completa. Para mover os dados para outro computador, instale o aplicativo e use **Restaurar backup**. Confira as quantidades de movimentações, caixinhas e transferências antes de confirmar a substituição. Você pode salvar um JSON do estado atual antes de restaurar outro.

O banco fica em `%LOCALAPPDATA%\ChaosControl\financeiro.sqlite3`. A desinstalação mantém o banco no perfil do usuário. O JSON e o banco local contêm os dados financeiros em texto legível para quem tiver acesso aos arquivos.

## 5. Testar e gerar o instalador

Para executar os testes em um banco temporário separado dos seus dados:

```powershell
powershell -NoProfile -ExecutionPolicy Bypass -File .\build.ps1 -Test
```

Os testes cobrem moeda brasileira, datas inválidas e bissextas, datas seriais do Excel, mês divergente, duplicatas no banco e no lote, totais, limites de depósito e retirada, visita às telas WPF, busca, gravação pelo formulário, persistência do tema, restauração de JSON e rollback em falhas. O teste de interface requer uma sessão gráfica do Windows.

Para recriar o instalador, instale o **NSIS 3** na máquina de desenvolvimento e execute:

```powershell
powershell -NoProfile -ExecutionPolicy Bypass -File .\build.ps1 -Test -Installer
```

Se o NSIS estiver em outro diretório, indique o compilador:

```powershell
powershell -NoProfile -ExecutionPolicy Bypass -File .\build.ps1 -Installer -NsisPath "C:\Ferramentas\NSIS\makensis.exe"
```

O executável e o instalador ficam em `dist\1.7.1\ChaosControl.exe` e `dist\1.7.1\ChaosControl-Setup-1.7.1.exe`. Para compartilhar o aplicativo com outra pessoa, basta enviar o instalador.

## 6. Melhorias futuras sugeridas

- Lançamentos recorrentes com revisão antes do vencimento.
- Orçamento por categoria com acompanhamento do previsto e do realizado.
- Backup automático com versões e opção de criptografia por senha.
- Regras de categorização por motivo durante a importação.
