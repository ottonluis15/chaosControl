# Contrato de integração v1 entre Chaos Control e Rottontina

Este documento pode ser copiado integralmente para os dois projetos. A pasta escolhida pelo usuário contém dois resumos independentes em JSON UTF-8. Cada instalação mantém seu banco privado.

| Arquivo definitivo | Único escritor | Leitor | Conteúdo |
| --- | --- | --- | --- |
| `chaoscontrol-export.json` | Chaos Control | Rottontina | Fluxo mensal confirmado e saldo acumulado das caixinhas |
| `rottontina-export.json` | Rottontina | Chaos Control | Meta do cofrinho e quatro indicadores pessoais |

## O que existe no Chaos Control 2.0.0

No projeto distribuído em `chaosControl.rar`, `app/store.js` abre o IndexedDB `chaos-control`, versão 1. A store `financeiro` guarda o perfil inteiro sob a chave `perfil`. O backup JSON nativo tem `Version: 1`, `Theme`, `Movements`, `Pockets`, `Transfers`, `Bank`, `Cards` e preferências de interface. A função `balances` de `app/finance.js` calcula os saldos em centavos inteiros.

| Campo interno | Significado na integração |
| --- | --- |
| `Movements[].Date`, `Cents`, `Pending` | Data civil local e valor com sinal. Movimento confirmado até a data de corte entra no fluxo do mês. |
| `Pockets[]` | Cadastro de caixinhas. `Goal` é o alvo individual em centavos. |
| `Transfers[].Date`, `PocketId`, `Cents` | Depósito positivo ou retirada negativa de uma caixinha. |
| `Bank.Transfers[]` | Transferências internas entre contas. Excluídas do fluxo agregado para evitar dupla contagem. |

A versão do aplicativo, a versão do backup interno e a versão deste contrato são independentes. O Chaos Control 2.0.0 do RAR requer um exportador para produzir o primeiro arquivo. O leitor manual do Rottontina continua aceitando o backup interno.

## Arquivo publicado pelo Chaos Control

```json
{
  "contractVersion": 1,
  "app": "chaoscontrol",
  "appVersion": "2.0.0",
  "updatedAt": "2026-12-10T15:00:00Z",
  "currency": "BRL",
  "months": [
    { "month": "2026-11", "income": 0, "expense": 0, "savings": 0, "balance": 0 },
    { "month": "2026-12", "income": 1000, "expense": 300, "savings": 100, "balance": 600 }
  ],
  "savingsTotal": 100
}
```

Use o dia civil local da publicação como corte inclusivo. Agrupe por `YYYY-MM` da operação. Some em centavos inteiros e divida por 100 ao serializar. Para reproduzir o disponível de `balances`, inclua os movimentos confirmados independentemente das marcações de conciliação e investimento.

| Campo | Regra |
| --- | --- |
| `income` | Soma dos movimentos positivos confirmados no mês. |
| `expense` | Soma do valor absoluto dos movimentos negativos confirmados no mês. |
| `savings` | Soma com sinal das transferências de caixinha no mês. Uma retirada reduz esse valor. |
| `balance` | Variação do disponível no mês, calculada por `income - expense - savings`. Pode ser negativa. |
| `savingsTotal` | Soma histórica com sinal de todas as transferências de caixinha até o corte, inclusive as anteriores ao primeiro mês publicado. |

Cada mês aparece no máximo uma vez. Publique uma linha com zeros para informar um mês consultado sem atividade. A ausência de linha significa que o mês está indisponível. Um perfil vazio pode publicar `months: []` e `savingsTotal: 0`. O saldo inicial de conta, a soma das metas de caixinhas e o saldo disponível acumulado representam conceitos distintos desses campos.

## Arquivo publicado pelo Rottontina

```json
{
  "contractVersion": 1,
  "app": "rottontina",
  "appVersion": "1.14.0",
  "updatedAt": "2026-12-10T15:01:00Z",
  "savingsGoal": { "name": "Reserva", "target": 5000 },
  "summary": {
    "habitsStreakBest": 7,
    "moodAvgMonth": 4.25,
    "energyAvgMonth": 3.5,
    "goalsDonePct": 50
  }
}
```

- `savingsGoal.name` é o nome da meta editável do Rottontina e `target` é o alvo em reais. O Chaos Control pode exibi-los.
- `habitsStreakBest` é o maior número de dias consecutivos concluídos por um mesmo hábito dentre os hábitos ativos cadastrados.
- `moodAvgMonth` e `energyAvgMonth` são médias independentes do Diário no mês local da publicação, até o dia de hoje. A escala é de 1 a 5. Cada média ignora as avaliações em branco e vale zero quando não há avaliações. Arredonde a duas casas.
- `goalsDonePct` é a porcentagem inteira de objetivos concluídos dentre os itens das áreas de Objetivos do ano, arredondada ao inteiro mais próximo. Sem itens, vale zero.
- Textos do Diário, nomes dos hábitos, lançamentos individuais e imagens permanecem nos bancos privados.

## Compatibilidade, escrita e recuperação

1. Exija todos os campos ilustrados, o identificador do dono, a versão inteira `1`, a moeda `BRL` no arquivo financeiro e uma versão de aplicativo textual. Ignore campos adicionais em qualquer nível. Exiba um aviso para uma versão de contrato desconhecida.
2. Datas de publicação usam ISO-8601 com hora e fuso. Os escritores devem preferir UTC com `Z`. Dinheiro usa números JSON com precisão de centavo, dentro da faixa inteira segura em centavos. Por exemplo, `12.5` representa R$ 12,50. A vírgula decimal fica na apresentação.
3. Cada escritor monta um resumo completo, serializa as publicações concorrentes do próprio app e escreve um temporário exclusivo na mesma pasta. Fecha o temporário e o renomeia sobre **o próprio** arquivo definitivo em uma única operação. Em caso de falha mantém a publicação anterior e limpa apenas o próprio temporário. Nunca apaga, renomeia ou sobrescreve o arquivo do outro aplicativo. O leitor abre apenas o nome definitivo.
4. Ausência do outro arquivo é esperada na primeira abertura. JSON truncado, versão incompatível, conteúdo inválido e perda de permissão devem gerar um aviso recuperável. No Rottontina, a última leitura válida daquela pasta segue visível durante a sessão, acompanhada de sua data original. Após trocar a pasta, desconectar ou reiniciar, é necessária uma leitura válida para mostrar os valores dela. Um problema de leitura não impede a publicação do próprio resumo.
5. O Rottontina lê ao abrir, ao voltar ao primeiro plano e em **Atualizar agora**. Publica ao abrir com pasta selecionada e após mudanças da meta, dos hábitos, dos objetivos ou do Diário, agrupando edições próximas. Um pedido de atualização provoca nova leitura, sem eco de publicações entre os apps.
6. No desktop, ambos escolhem a mesma pasta local. No Android, ambos escolhem a mesma árvore no seletor do sistema e guardam suas respectivas permissões persistentes. A raiz **Integração Rottontina** oferece substituição atômica por renomeação. Outras pastas locais dependem do provedor e das permissões do sistema. Se o provedor impedir a substituição segura, a publicação falha com aviso. A raiz dedicada fica nos dados do Rottontina e é removida ao desinstalá-lo ou limpar seus dados. **Desconectar pasta** encerra o vínculo e preserva os arquivos.
7. A PWA mantém a alternativa de importar o backup manualmente em **Finanças → Gestor**. O seletor desta integração está disponível no cliente Electron e no aplicativo Android.

## Uso na interface e deep links

Em **Configurações**, escolha a pasta. Na **Calculadora mensal**, a opção **Usar dados do Chaos Control** é específica de cada mês. Quando ligada, as quatro medidas vêm da linha publicada e recebem selo de origem. Desligá-la recupera os lançamentos manuais daquele mês. A meta continua editável e a barra usa o total histórico das caixinhas enquanto a pasta estiver conectada. A Página Inicial e VIDA EM RESUMO mostram o resumo e o horário de publicação.

| Pedido | Comportamento |
| --- | --- |
| `chaoscontrol://sync` | O botão de abertura do Gestor pede que o Chaos Control publique o resumo. O receptor precisa registrar o esquema e atender ao pedido. |
| `rottontina://sync` | Abre o Gestor do Rottontina e relê a pasta. |
| `rottontina://calculator`, `rottontina://settings`, `rottontina://home` | Abre respectivamente a Calculadora, Configurações ou Página Inicial e atualiza a leitura. |

O pedido usa o manipulador de protocolo registrado no sistema. A confirmação de atualização é a data gravada pelo dono em `updatedAt`. Retornar ao Rottontina também inicia nova leitura. Para verificar a integração antes da chegada do novo Chaos Control, salve o primeiro exemplo em uma pasta de teste e selecione dezembro de 2026 na Calculadora. O saldo mensal esperado é R$ 600,00 e o acumulado das caixinhas é R$ 100,00.
