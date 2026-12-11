# Changelog

## [2.1.0] - 2026-12-10

### Adicionado

- Integração com o Rottontina no Windows e Android por pasta compartilhada, com publicação financeira atômica e leitura da meta e dos indicadores pessoais.
- Sincronização por `chaoscontrol://sync`, abertura do Rottontina e identificação da versão nas Configurações.

## [2.0.0] - 2026-11-30

- Aplicativo migrado para JavaScript, com instalador Windows, projeto Android e PWA instalável no celular e desktop.
- Dados locais em IndexedDB, migração do banco SQLite da edição Windows e restauração dos backups JSON anteriores.
- Interface adaptada ao toque, com o mesmo conjunto de telas financeiras nos dois formatos.

## [1.7.1] — 2026-11-29

- Botão flutuante de nova movimentação com arrasto por mouse ou toque, posição salva por perfil e restauração do canto inferior direito em Configurações.

## [1.7.0] — 2026-11-29

- Busca global com filtros combináveis e paginação para movimentações e as duas pontas de transferências entre contas.
- Cadastro de documento e tags e registro da data de inclusão de novos lançamentos.

## [1.6.0] — 2026-11-29

- Extrato por conta e mês com saldo anterior, resultado, saldo final e acumulados confirmados e projetados.
- Transferências entre contas, renomeação de conta, conciliação de lançamentos, filtros, exportação e impressão do extrato.

## [1.5.0] — 2026-11-29

- Tela de contas a pagar e receber com períodos semanais, mensais e personalizados, resumo financeiro e filtros de vencimento.
- Baixa de pagamentos e recebimentos, destaque para atrasos, exportação CSV e impressão da lista filtrada.

## [1.4.0] — 2026-11-29

- Nova tela de despesas mensais por categoria com filtro por conta, total do período, gráficos de pizza e barras e consulta dos lançamentos de cada categoria.

## [1.3.0] — 2026-11-29

- Personalização da visão geral com até três colunas, rolagem por painel e seleção de painéis com busca.
- Preferências salvas no SQLite do perfil do Windows e incluídas no backup JSON.
- Opção de marcar lançamentos vinculados a investimentos e incluí-los ou excluí-los da visão geral.

## [1.2.0] — 2026-11-29

- Visão geral mensal com seis cards, seletor lateral de mês e grade adaptável de uma a três colunas.
- Saldos confirmados e projetados por conta, despesas pendentes e gráficos de resultado e categorias em pizza ou barras.
- Cadastro de cartões por apelido e associação de conta, categoria, cartão e situação ao lançamento.

## [1.1.0] — 2026-11-29

### Adicionado

- Modo de edição no histórico mensal para editar ou excluir a movimentação selecionada.
- Confirmação individual de exclusão com motivo, data e valor do lançamento. O botão de confirmação é liberado ao digitar **EXCLUIR**.

### Melhorado

- Barras de rolagem com mais contraste nos temas claro e escuro, alça arrastável e navegação por página ao clicar no trilho.
- Atualização da lista e dos totais após excluir uma movimentação, com a busca ainda aplicada.

## [1.0.0] — 2026-11-29

### Adicionado

- Visão geral com saldo, entradas, saídas, gráficos e últimas movimentações.
- Cadastro de ganhos e gastos e histórico organizado por ano e mês, com busca e ordenação.
- Caixinhas com metas opcionais, depósitos, retiradas e histórico próprio.
- Importação e exportação de Excel e CSV, com prévia de erros e duplicatas antes de importar.
- Backup e restauração em JSON, armazenamento local em SQLite e temas claro e escuro.
- Instalador para Windows e funcionamento offline.
