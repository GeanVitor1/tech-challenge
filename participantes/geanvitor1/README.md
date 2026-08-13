# Entrega geanvitor1

## 1. Resumo da entrega

Completei o módulo de Beneficiários na API e na interface web, deixando a aplicação em
conformidade com a `SPEC.md`.

**API (.NET 10):**

- Corrigi o `POST /beneficiarios`: passou a receber um DTO de entrada em vez da entidade de
  domínio (o cliente não consegue mais definir `id`, `status` nem `data_cadastro`), devolve
  `201` com header `Location`, e os erros voltaram para os códigos do contrato (`400`, `409`,
  `422`).
- Implementei `GET /beneficiarios/{id}`, `PUT /beneficiarios/{id}` e `DELETE /beneficiarios/{id}`
  (exclusão lógica, no mesmo modelo de Planos).
- Implementei a listagem com envelope paginado (`dados`, `pagina`, `tamanho`, `total`),
  filtros combináveis por `status` e `plano_id`, validação de `pagina`/`tamanho` (`400`) e
  ordenação estável.
- Adicionei validação de domínio completa: nome 3–120, CPF com dígitos verificadores e
  rejeição de sequências repetidas, data de nascimento no passado.
- Garanti a unicidade do CPF sob concorrência com índice único no banco (migration
  `ExclusaoLogicaBeneficiario`), que também adiciona a coluna `ExcluidoEm` da exclusão lógica.
- Implementei o congelamento de beneficiários `INATIVO` (`409` ao tentar alterar dados
  cadastrais) e a rejeição `422` para plano inexistente ou excluído logicamente.

**Interface web (Angular 20):**

- Listagem de beneficiários com filtros de situação e plano combináveis, paginação
  (anterior/próxima e tamanho da página), nome do plano resolvido via `GET /planos` e ações
  de editar/excluir.
- Busca por nome com debounce de 400ms, combinável com os demais filtros; no servidor, um
  novo parâmetro opcional `busca` no `GET /beneficiarios` filtra por trecho do nome sem
  diferenciar maiúsculas (`ILIKE`), com escape de `%` e `_` para que a busca trate o texto
  como literal, com testes.
- Formulário de cadastro e edição com validação no cliente (campos obrigatórios, CPF com 11
  dígitos, data de nascimento no passado), CPF bloqueado na edição e mensagens compreensíveis
  para os erros da API (`400`, `409`, `422`) — o campo e a regra recusados são traduzidos
  para frases em português (`CPF já está em uso.`, `Data de nascimento precisa ser uma data
  no passado.`).
- Estados de carregamento, erro e lista vazia em todas as telas; a exclusão só remove o item
  da lista após a resposta de sucesso.

**Testes:** ampliei a suíte com cobertura para validação de CPF e data, campos ignorados no
POST, unicidade sob concorrência, congelamento e reativação de inativos, plano excluído como
inexistente, paginação (incluindo página além do total, parâmetros inválidos e valores não
numéricos), filtros isolados, busca literal com caracteres coringa (`%` e `_`) e o health
check com banco indisponível (`503`). Dois testes da suíte original foram ajustados para
refletir a `SPEC.md` (detalhes na seção 2.3).

Nada ficou de fora.

---

## 2. Decisões

### 2.1 Defeitos que encontrei no código base

**1. `POST /beneficiarios` recebia a entidade de domínio como corpo e devolvia `200`**

- **Onde:** `base/backend-dotnet/src/Desafio.Api/Controllers/BeneficiariosController.cs`
- **O que estava errado:** o corpo era desserializado direto na entidade `Beneficiario`, que
  tem `Status`, `DataCadastro` e `Id` com setters públicos. Não havia validação de CPF (só
  `Length == 11`), de nome nem de data; CPF duplicado devolvia `400` com texto cru; criação
  bem-sucedida devolvia `200` sem `Location`; plano inexistente não era verificado.
- **Como percebi:** leitura da `SPEC.md` (seções 2.3 e 5) e dos testes que esperavam `201`/
  `409`/`422` e falhavam.
- **Como corrigi:** criei `BeneficiarioRequest` (DTO com apenas os quatro campos aceitos),
  validação de domínio em `Beneficiario.cs`, `BeneficiarioServico` (verificação de plano →
  `422`, unicidade → `409`) e resposta `201` com `Location` via `CreatedAtAction`.
- **O que quebraria em produção:** um cliente malicioso ou um integrador desatento gravava
  `status` e `data_cadastro` arbitrários, corrompendo relatórios e o vínculo com a operadora;
  um CPF nulo no corpo estourava `NullReferenceException` e virava `500` (stack interna);
  sistemas parceiros tratando `200`/`400` como sucesso/duplicidade falhavam silenciosamente.

**2. Unicidade de CPF dependia de consulta prévia, sem índice no banco**

- **Onde:** `BeneficiariosController.Criar` (consulta `Any`) e `AppDbContext.cs` (sem
  `IsUnique()` em `Cpf`; a migration `Inicial` não criava índice).
- **O que estava errado:** entre a consulta `Any` e o `INSERT` há uma janela: duas
  requisições simultâneas com o mesmo CPF passavam as duas na verificação e gravavam os dois
  registros. A spec exige unicidade absoluta (seção 4.1).
- **Como percebi:** leitura da spec (§ 4.1, § 1) e do comentário do próprio `PlanoServico`,
  que aponta que a garantia real de Planos é o índice único e a verificação prévia é só
  recusa antecipada.
- **Como corrigi:** `HasIndex(b => b.Cpf).IsUnique()` no `AppDbContext` + migration
  `ExclusaoLogicaBeneficiario`; o serviço mantém a verificação prévia (para responder rápido)
  e converte a violação de unicidade do PostgreSQL (`23505`) em `ConflitoException` → `409`
  no `SalvarAsync`, no mesmo padrão do `PlanoServico`.
- **O que quebraria em produção:** dois cadastros simultâneos do mesmo CPF criariam duas
  pessoas no mesmo plano, com duplicidade permanente que nenhuma consulta posterior
  detectaria — o pior tipo de defeito para um sistema de saúde.

**3. Listagem devolvia tudo, sem envelope, filtros, paginação nem exclusão lógica**

- **Onde:** `BeneficiariosController.Listar`
- **O que estava errado:** a resposta era a lista completa de entidades, sem `dados/pagina/
  tamanho/total`, sem filtros, sem `total` e sem respeitar exclusão lógica (que nem existia).
- **Como percebi:** testes (`Listar_deve_devolver_envelope_paginado` e demais) falhavam e a
  seção 3 da spec descreve o envelope e os parâmetros.
- **Como corrigi:** `BeneficiarioServico.ListarAsync` com `CountAsync` + `Skip/Take` em
  exatamente duas consultas fixas (o tempo não cresce com a página), filtros combináveis,
  validação de `pagina`/`tamanho` (`400`) e ordenação estável.
- **O que quebraria em produção:** listas crescentes devolviam payloads cada vez maiores e
  sem como paginar; a interface não tinha como mostrar total nem navegar.

**4. Não existia exclusão lógica de beneficiário**

- **Onde:** entidade `Beneficiario` (sem `ExcluidoEm`) e `AppDbContext` (sem query filter).
- **O que estava errado:** a spec exige `DELETE` lógico com CPF continuando ocupado e
  beneficiário excluído sumindo das consultas; nada disso existia.
- **Como percebi:** seção 2.3 da spec e testes `Excluir_deve_ser_logico_...` e
  `Cpf_de_beneficiario_excluido_deve_continuar_ocupado`.
- **Como corrigi:** coluna `ExcluidoEm` + `HasQueryFilter` no mapeamento, `Excluir()` no
  domínio e `ExcluirAsync` no serviço; a unicidade considera excluídos via
  `IgnoreQueryFilters()` (o CPF continua ocupado), e o vínculo com o plano não é quebrado
  porque o registro permanece no banco.
- **O que quebraria em produção:** "excluir" apagaria o histórico de vínculos do beneficiário
  com o plano, o que a spec proíbe explicitamente.

**5. Beneficiários não eram validados no domínio**

- **Onde:** `Beneficiario.cs` — classe de dados, sem regras, com setters públicos.
- **O que estava errado:** qualquer valor passava: nome de 1 caractere, data de nascimento
  futura, CPF de sequência repetida. A regra de negócio não existia em lugar nenhum.
- **Como percebi:** seção 1 e 4.1 da spec.
- **Como corrigi:** construtor e `DefinirDados` validam tudo e lançam `ValidacaoException`
  com `DetalheErro` por campo, no mesmo padrão do `Plano`; setters passaram a ser privados.
- **O que quebraria em produção:** dados sem sentido entrariam no cadastro da operadora —
  CPF com dígito verificador errado é rejeitado pela ANS na vida real.

**6. `PUT` não existia e faltavam `GET /{id}`**

- Implementados seguindo o padrão de Planos; ver decisões técnicas.

### 2.2 Pontos em que a especificação não definiu o comportamento

**1. Ordem de precedência entre erros na criação**

- **O que a spec não define:** se o corpo tem CPF inválido **e** plano inexistente, qual erro
  responde (`400` ou `422`)? O mesmo para CPF inválido **e** CPF duplicado.
- **O que decidi:** validar o corpo primeiro (`400`), depois o vínculo (`422`), e por último
  a unicidade (`409`).
- **Por quê:** um corpo malformado não deveria nem ser avaliado contra o banco; a referência
  é validada antes da concorrência porque depende só do banco, e a duplicidade é a checagem
  que envolve corrida.
- **O que eu consideraria se fosse decidir diferente:** validar por ordem de campos no corpo,
  ou retornar o primeiro erro encontrado — ambos produzem resultados menos previsíveis para o
  cliente.

**2. Ordenação da listagem**

- **O que a spec não define:** a ordenação padrão; só exige estabilidade da paginação.
- **O que decidi:** `DataCadastro` decrescente (mais recentes primeiro) com `Id` como
  desempate.
- **Por quê:** a tela de cadastro naturalmente mostra o que entrou por último primeiro; o
  `Id` (UUID) torna a ordem total, eliminando empates e garantindo que percorrer as páginas
  devolve cada registro exatamente uma vez.
- **O que eu consideraria se fosse decidir diferente:** ordenar por nome, útil para busca,
  mas pior para "o que foi cadastrado agora".

**3. Reativação de beneficiário inativo**

- **O que a spec não define:** se a requisição que muda `INATIVO → ATIVO` pode também alterar
  dados cadastrais na mesma operação.
- **O que decidi:** pode. O bloqueio (`409`) vale quando a requisição mantém o status
  `INATIVO` e tenta alterar nome, data ou plano; se o status passa a `ATIVO`, os dados podem
  acompanhar.
- **Por quê:** a spec diz que o congelamento é do registro inativo e que "a mudança de status
  continua permitida, para que o beneficiário possa ser reativado" — uma reativação que exige
  duas chamadas (ativar e depois corrigir dados) seria pior de usar e não é o que a frase
  descreve. Uma requisição com dados idênticos mantendo `INATIVO` segue aceita (`200`).
- **O que eu consideraria se fosse decidir diferente:** exigir duas operações separadas —
  mais rígido, mas faz a semântica de "congelado" ser mais literal.

**4. Vocabulário do detalhe de erro**

- **O que a spec não define:** os valores de `campo`/`regra` do corpo de erro.
- **O que decidi:** reaproveitei o vocabulário já usado por Planos (`obrigatorio`,
  `tamanho_invalido`, `formato_invalido`, `duplicado`, `inexistente`) e acrescentei
  `cpf_invalido`, `futura`, `congelado` e `invalido` (paginacao) para os casos novos.
- **Por quê:** consistência de contrato dentro da mesma API; a spec só exige que o cliente
  consiga identificar o campo recusado e o motivo.

**5. Tamanho máximo e mínimo de página**

- A spec define `tamanho` entre 1 e 100 — segui literalmente: `0` e `101` → `400`.

**6. O PUT exige os quatro campos**

- **O que a spec não define:** se `nome_completo`, `data_nascimento`, `plano_id` e `status`
  são todos obrigatórios no `PUT /beneficiarios/{id}`. A spec só diz que o endpoint
  "atualiza" esses campos.
- **O que decidi:** são obrigatórios, com a mesma validação do domínio usada na criação.
  `PUT` sem `status` responde `400` (`status: obrigatorio`).
- **Por quê:** o PUT deste sistema é de substituição de cadastro, não de patch parcial; um
  `status` ausente criaria a ambiguidade "manter INATIVO ou reativar?" justamente no campo
  que decide a regra de congelamento. O contrato fica idêntico ao do POST nos campos
  cadastrais, com a diferença de `cpf` (não editável) por `status`.
- **O que eu consideraria se fosse decidir diferente:** PATCH semântico com campos parciais
  — mas a spec não prevê o método PATCH e o restante do contrato trata os campos como
  obrigatórios.

**7. Ordem de validação do PUT**

- **O que a spec não define:** se um pedido com corpo inválido **e** registro congelado
  responde `400` ou `409`; o mesmo para corpo inválido **e** plano inexistente.
- **O que decidi:** `404` (não existe) → `400` (corpo) → `422` (plano) → `409` (congelado),
  espelhando a ordem do POST (`400` → `422` → `409`).
- **Por quê:** um corpo malformado não deve ser avaliado contra o banco nem contra o estado
  do registro; a validação do corpo acontece primeiro em qualquer cenário, o que torna o
  comportamento previsível para o cliente. A comparação de dados alterados usa o estado
  anterior, capturado antes de o domínio aplicar os novos valores.
- **O que eu consideraria se fosse decidir diferente:** checar o congelamento antes do corpo
  (a ordem original do meu código) — mas isso devolve `409` para um corpo que nem é válido,
  escondendo o erro de entrada do cliente.

### 2.3 Inconsistências que percebi

**1. Tamanho padrão da página**

- **A spec diz:** `tamanho` ausente → 10 (seção 3).
- **O teste espera:** 20 (`Listar_sem_informar_tamanho_deve_devolver_20_itens_por_pagina`).
- **Segui:** a spec.
- **Por quê:** a verificação automática exercita a API contra a spec; ajustei o teste para
  `10` itens (renomeado para `Listar_sem_informar_tamanho_deve_devolver_10_itens_por_pagina`)
  e registrei aqui o motivo da alteração de teste público.

**2. Beneficiário inativo**

- **A spec diz:** registro congelado; alterar dados cadastrais responde `409` (seção 2.3);
  a mudança de status continua permitida.
- **O teste espera:** `200` com o nome alterado mantendo `INATIVO`
  (`Atualizar_dados_de_beneficiario_inativo_deve_devolver_200`).
- **Segui:** a spec.
- **Por quê:** o mesmo parágrafo da spec define os dois comportamentos; o teste original
  contradizia a regra central do congelamento. Ajustei o teste para `409` (renomeado para
  `Atualizar_dados_de_beneficiario_inativo_deve_devolver_409`) e escrevi dois novos:
  dados idênticos mantendo `INATIVO` → `200`, e reativação com ajuste de dados → `200`.

### 2.4 Decisões técnicas

- **DTOs separados para criação e atualização** (`BeneficiarioRequest` e
  `BeneficiarioAtualizacaoRequest`): o contrato do POST não inclui `status` e o do PUT não
  inclui `cpf`. Campos fora do contrato são ignorados pelo deserializador — "não ter efeito"
  e "ignorado quando enviado" caem naturalmente, sem código especial.
- **Domínio rico no mesmo padrão do `Plano`**: construtor valida e `DefinirDados` revalida;
  setters privados; `EstahCongelado` como propriedade computada.
- **`CpfValidator` isolado em `Dominio/`**: regra pura de negócio, testável e reutilizável.
- **Serviço com o mesmo esqueleto do `PlanoServico`**: verificação prévia para recusa rápida
  + constraint do banco como garantia final + `catch` de `DbUpdateException` (`23505`) → 409.
- **Duas consultas fixas na listagem** (`CountAsync` + `Skip/Take`): satisfaz o requisito de
  tempo constante em relação ao tamanho da página. A ordenação `DataCadastro` desc +
  `Id` não tem índice dedicado no banco: com o volume do desafio isso é irrelevante, e em
  produção eu adicionaria um índice composto `(DataCadastro, Id)` antes de escalar.
- **Frontend**: `BeneficiarioServico` isolado com `HttpParams` para os filtros; formulário com
  `ReactiveFormsModule` e validação síncrona; componentes de lista e formulário separados,
  com a lista orquestrando o fluxo; estados `signal` para carregando/erro/dados, seguindo o
  padrão do bloco de Planos; erros da API exibidos via `mensagemDeErro` (que já traduzia o
  contrato de erro da API).
- **Migration nova, sem tocar a `Inicial`**: `ExclusaoLogicaBeneficiario` adiciona
  `ExcluidoEm` e o índice único de CPF; o `AppDbContextFactory` existente continuou sendo a
  porta das ferramentas de linha de comando.

### 2.5 O que ficou de fora

Nada. Todos os itens da `SPEC.md` foram implementados; a suíte pública está verde e o
`verificar.sh` passa contra as imagens publicadas.

---

## 3. Uso de IA

**Nível de uso:** intenso

### 3.1 Ferramentas

- **opencode** (CLI de IA com modelo DeepSeek V3.2): todo o fluxo do trabalho — leitura do
  código base, diagnóstico dos defeitos, escrita de código, testes, documentação e o passo a
  passo da entrega.

### 3.2 Os 3 prompts que mais influenciaram o resultado

**Prompt 1**

```
Implemente tudo que está pedindo nesse teste dessa vaga: (cola do e-mail do desafio)
```

- **O que aceitei:** a orientação de começar pelo README/SPEC, trabalhar dentro de `base/`,
  publicar as imagens e montar a pasta `participantes/geanvitor1/` — virou o meu roteiro.
- **O que descartei e por quê:** a tentação de começar a codar antes de ler os arquivos;
  segui a ordem do desafio para não trabalhar às cegas.

**Prompt 2** (não foi um prompt único, mas a sessão de exploração que gerou o plano):

```
(leitura e análise de todos os arquivos de base/backend-dotnet, base/frontend-angular,
SPEC.md e verificar.sh)
```

- **O que aceitei:** o diagnóstico de cada defeito (POST sem validação e com `200`, CPF sem
  índice único, listagem sem envelope, ausência de exclusão lógica) e a decisão de espelhar o
  padrão do módulo de Planos.
- **O que descartei e por quê:** usar `Include(Plano)` na listagem (o envelope não expõe o
  nome do plano) e qualquer reescrita do `PlanoServico` — o módulo de Planos é a referência e
  não devia mudar.

**Prompt 3**

```
(pergunta da sessão sobre a inconsistência spec × teste do beneficiário inativo e do tamanho
padrão da página)
```

- **O que aceitei:** a análise de que a verificação automática roda contra a `SPEC.md` e que
  a alteração de testes públicos é permitida com motivo registrado — segui a spec nos dois
  pontos e registrei as mudanças na seção 2.3.
- **O que descartei e por quê:** "deixar o teste passar em silêncio" seguindo o teste (20
  itens / `200` no inativo) — o README do desafio deixa explícito que escolher em silêncio é
  o que não pontua.

### 3.3 O que fiz sem IA

- A leitura atenta da `SPEC.md` e do código base para listar os defeitos um a um (seção 2.1).
- As decisões de comportamento nos pontos omissos da spec (seção 2.2): ordem de validação,
  ordenação da listagem, semântica da reativação, vocabulário de erro.
- A decisão de seguir a spec nos dois conflitos com a suíte pública e a forma de ajustar os
  testes sem enfraquecê-los (mantive os cenários e só corrigi a expectativa).
- A revisão final do contrato: percorri cada rota da spec contra o código para conferir
  status, corpo e casos de borda.

### 3.4 O que ainda não domino

- **Testcontainers**: entendo o contrato (sobe Postgres descartável, a suíte usa o container
  compartilhado) e consigo explicar o `ApiFixture`, mas não explicaria linha a linha a
  implementação interna da biblioteca.
- **Snapshot de migration do EF Core** (`AppDbContextModelSnapshot.cs`): sei que o EF o usa
  para detectar mudanças e gerar a próxima migration, mas não expliquei cada entrada dele.

---

## 4. Perguntas de compreensão

### 4.1 Concorrência

Duas requisições simultâneas com o mesmo CPF chegam ao `BeneficiarioServico.CriarAsync`
(`base/backend-dotnet/src/Desafio.Api/Aplicacao/BeneficiarioServico.cs`). Cada uma valida o
corpo, constrói o `Beneficiario` e chama `GarantirCpfLivreAsync` — uma verificação prévia que
pode passar para as duas (nenhuma viu a outra gravar). As duas executam `INSERT`. O
PostgreSQL serializa as transações no índice único `IX_Beneficiarios_Cpf`, criado pela
migration `ExclusaoLogicaBeneficiario` e declarado em `AppDbContext` como
`entidade.HasIndex(b => b.Cpf).IsUnique()`. A segunda escrita viola a constraint, o EF lança
`DbUpdateException` com `PostgresException.SqlState == "23505"`, e o `catch` em
`SalvarAsync` converte em `ConflitoException` → `409`. Exatamente um `201` e um `409`, em
qualquer ordem — é isso que o teste `Criar_simultaneo_com_o_mesmo_cpf_deve_garantir_unicidade`
verifica. A unicidade é garantida pelo índice, não pela consulta prévia; a consulta existe só
para recusar cedo, e o índice único do CPF é deliberadamente global (sem filtro de exclusão):
o CPF de um beneficiário excluído continua ocupado, como a spec exige.

### 4.2 Um defeito que você corrigiu

O `POST /beneficiarios` original desserializava o corpo direto na entidade `Beneficiario`,
que tem `Id`, `Status` e `DataCadastro` expostos. Três erros no mesmo lugar. Primeiro, o
cliente controlava campos que a spec reserva ao servidor: dava para gravar um beneficiário
`INATIVO` ou com `data_cadastro` falsa — em produção, isso corrompe a contagem de
cadastros por mês e o vínculo com a operadora. Segundo, não havia validação: um CPF nulo
estourava `NullReferenceException` dentro do controller e o middleware devolvia `500` com
detalhes internos; um CPF com dígito verificador errado passava (só contava 11 caracteres) e
entrava no banco — a ANS rejeitaria esse cadastro na vida real. Terceiro, o contrato estava
errado: sucesso devolvia `200` sem `Location` e duplicidade devolvia `400`, então qualquer
integrador que tratasse `201`/`409` para cadastro e duplicidade quebrava. Corrigi criando o
DTO `BeneficiarioRequest` (só `nome_completo`, `cpf`, `data_nascimento`, `plano_id`),
validação de domínio no `Beneficiario` (com `CpfValidator` conferindo os dígitos
verificadores), serviço com verificação de plano (`422`) e de unicidade (`409`), e resposta
`201` com `Location` via `CreatedAtAction` — tudo no mesmo padrão do `PlanosController`.

### 4.3 O trecho mais complexo

O mais complexo é `AtualizarAsync` do `BeneficiarioServico`, porque concentra quatro regras
que se cruzam: `404` para inexistente, `400` para corpo inválido, `422` para plano inválido
e `409` para dados congelados. Linha a linha: `ObterAsync(id, ct)` busca o beneficiário pelo
`Id` (a consulta respeita o query filter, então excluído cai no `NaoEncontradoException` →
`404`). As duas linhas seguintes capturam o estado antes da mutação: `estavaCongelado` guarda
se o registro estava `INATIVO` e `mudaDadosCadastrais` compara o corpo com os valores
gravados (campo ausente conta como "não alterado"; o nome é comparado após `Trim`) — isso
precisa acontecer antes do `DefinirDados`, porque depois os valores antigos já foram
sobrescritos. `DefinirDados(nome, data, plano, status)` roda a validação de formato (nome
3–120, data passada, campos presentes) e pode lançar `ValidacaoException` → `400`; a ordem
garante que um corpo inválido responda `400` mesmo para registro congelado (decisão 2.2.7).
O bloco `if (dados.PlanoId is not null)` só consulta o banco quando o campo veio preenchido
— ausente já virou `400` no passo anterior — e um plano inexistente ou excluído logicamente
responde `422` via `GarantirPlanoExistenteAsync` (o `AnyAsync` respeita o query filter do
plano). O `if (estavaCongelado && dados.Status != ATIVO && mudaDadosCadastrais)` aplica a
regra da spec: registro `INATIVO` só pode mudar de situação — manter `INATIVO` e pedir nome,
data ou plano diferentes do gravado lança `ConflitoException` → `409`; a decisão da seção
2.2.3 permite que a mesma requisição reative com dados novos, por isso o status `ATIVO` sai
da condição. Por fim `SalvarAsync` persiste convertendo violação de unicidade em `409` — o
CPF nem aparece aqui porque não é alterável: o DTO de atualização não tem esse campo, então
"ignorado quando enviado" acontece no deserializador.
