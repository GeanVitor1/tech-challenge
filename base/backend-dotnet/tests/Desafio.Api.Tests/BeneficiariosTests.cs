using System.Net;
namespace Desafio.Api.Tests;

[Collection(ColecaoDaApi.Nome)]
public class BeneficiariosTests(ApiFixture fixture) : IAsyncLifetime
{
    private HttpClient Client => fixture.Client;

    public Task InitializeAsync() => fixture.LimparAsync();

    public Task DisposeAsync() => Task.CompletedTask;

    private static object CorpoDeCriacao(string cpf, Guid? planoId = null) => new
    {
        NomeCompleto = "Maria Aparecida da Silva",
        Cpf = cpf,
        DataNascimento = "1990-05-12",
        PlanoId = planoId ?? Planos.Bronze
    };

    // ------------------------------------------------------------------ criação

    [Fact]
    public async Task Criar_deve_devolver_201_com_header_location()
    {
        var resposta = await Client.PostAsync("/beneficiarios", Http.Json(CorpoDeCriacao("52998224725")));

        Assert.Equal(HttpStatusCode.Created, resposta.StatusCode);
        Assert.NotNull(resposta.Headers.Location);

        var corpo = await resposta.CorpoAsync();
        Assert.NotEqual(Guid.Empty, corpo.GetProperty("id").GetGuid());
        Assert.Equal("52998224725", corpo.GetProperty("cpf").GetString());
        Assert.Equal("ATIVO", corpo.GetProperty("status").GetString());
    }

    [Fact]
    public async Task Criar_com_cpf_ja_cadastrado_deve_devolver_409()
    {
        await Client.PostAsync("/beneficiarios", Http.Json(CorpoDeCriacao("71428793860")));

        var resposta = await Client.PostAsync("/beneficiarios", Http.Json(CorpoDeCriacao("71428793860")));

        Assert.Equal(HttpStatusCode.Conflict, resposta.StatusCode);
    }

    [Fact]
    public async Task Criar_com_plano_inexistente_deve_devolver_422()
    {
        var resposta = await Client.PostAsync(
            "/beneficiarios",
            Http.Json(CorpoDeCriacao("39053344705", Planos.Inexistente)));

        Assert.Equal(HttpStatusCode.UnprocessableEntity, resposta.StatusCode);
    }

    [Fact]
    public async Task Criar_com_plano_excluido_deve_devolver_422()
    {
        var criacao = await Client.PostAsync("/planos", Http.Json(new
        {
            Nome = "Plano Temporario",
            CodigoRegistroAns = "200005"
        }));

        var planoId = (await criacao.CorpoAsync()).GetProperty("id").GetGuid();
        await Client.DeleteAsync($"/planos/{planoId}");

        var resposta = await Client.PostAsync(
            "/beneficiarios",
            Http.Json(CorpoDeCriacao("39053344705", planoId)));

        Assert.Equal(HttpStatusCode.UnprocessableEntity, resposta.StatusCode);
    }

    [Theory]
    [InlineData("11111111111")]
    [InlineData("12345678900")]
    public async Task Criar_com_cpf_invalido_deve_devolver_400(string cpf)
    {
        var resposta = await Client.PostAsync("/beneficiarios", Http.Json(CorpoDeCriacao(cpf)));

        Assert.Equal(HttpStatusCode.BadRequest, resposta.StatusCode);
    }

    [Fact]
    public async Task Criar_com_data_de_nascimento_futura_deve_devolver_400()
    {
        var resposta = await Client.PostAsync("/beneficiarios", Http.Json(new
        {
            NomeCompleto = "Maria Aparecida da Silva",
            Cpf = "52998224725",
            DataNascimento = "2099-01-01",
            PlanoId = Planos.Bronze
        }));

        Assert.Equal(HttpStatusCode.BadRequest, resposta.StatusCode);
    }

    [Fact]
    public async Task Criar_com_nome_curto_deve_devolver_400()
    {
        var resposta = await Client.PostAsync("/beneficiarios", Http.Json(new
        {
            NomeCompleto = "ab",
            Cpf = "52998224725",
            DataNascimento = "1990-05-12",
            PlanoId = Planos.Bronze
        }));

        Assert.Equal(HttpStatusCode.BadRequest, resposta.StatusCode);
    }

    [Fact]
    public async Task Criar_deve_ignorar_id_status_e_data_cadastro_enviados_pelo_cliente()
    {
        var idEnviado = Guid.NewGuid();

        var resposta = await Client.PostAsync("/beneficiarios", Http.Json(new
        {
            Id = idEnviado,
            NomeCompleto = "Maria Aparecida da Silva",
            Cpf = "52998224725",
            DataNascimento = "1990-05-12",
            PlanoId = Planos.Bronze,
            Status = "INATIVO",
            DataCadastro = "2001-01-01T00:00:00Z"
        }));

        Assert.Equal(HttpStatusCode.Created, resposta.StatusCode);

        var corpo = await resposta.CorpoAsync();
        Assert.NotEqual(idEnviado, corpo.GetProperty("id").GetGuid());
        Assert.Equal("ATIVO", corpo.GetProperty("status").GetString());
        Assert.NotEqual("2001-01-01T00:00:00Z", corpo.GetProperty("data_cadastro").GetString());
    }

    [Fact]
    public async Task Criar_simultaneo_com_o_mesmo_cpf_deve_garantir_unicidade()
    {
        var respostas = await Task.WhenAll(
            Client.PostAsync("/beneficiarios", Http.Json(CorpoDeCriacao("52998224725"))),
            Client.PostAsync("/beneficiarios", Http.Json(CorpoDeCriacao("52998224725"))));

        var statuses = respostas
            .Select(resposta => resposta.StatusCode)
            .OrderBy(status => status)
            .ToList();

        Assert.Equal(
            [HttpStatusCode.Created, HttpStatusCode.Conflict],
            statuses);
    }

    // ------------------------------------------------------------------ consulta por id

    [Fact]
    public async Task Obter_deve_devolver_o_beneficiario()
    {
        var beneficiario = (await fixture.SemearBeneficiariosAsync(1)).Single();

        var resposta = await Client.GetAsync($"/beneficiarios/{beneficiario.Id}");

        Assert.Equal(HttpStatusCode.OK, resposta.StatusCode);

        var corpo = await resposta.CorpoAsync();
        Assert.Equal(beneficiario.Id, corpo.GetProperty("id").GetGuid());
        Assert.Equal(beneficiario.Cpf, corpo.GetProperty("cpf").GetString());
        Assert.Equal(Planos.Bronze, corpo.GetProperty("plano_id").GetGuid());
    }

    [Fact]
    public async Task Obter_inexistente_deve_devolver_404()
    {
        var resposta = await Client.GetAsync($"/beneficiarios/{Guid.NewGuid()}");

        Assert.Equal(HttpStatusCode.NotFound, resposta.StatusCode);
    }

    // ------------------------------------------------------------------ atualização

    [Fact]
    public async Task Atualizar_deve_alterar_os_dados_do_beneficiario()
    {
        var beneficiario = (await fixture.SemearBeneficiariosAsync(1)).Single();

        var resposta = await Client.PutAsync($"/beneficiarios/{beneficiario.Id}", Http.Json(new
        {
            NomeCompleto = "Joana Ribeiro Nunes",
            DataNascimento = "1985-03-20",
            PlanoId = Planos.Ouro,
            Status = "ATIVO"
        }));

        Assert.Equal(HttpStatusCode.OK, resposta.StatusCode);

        var corpo = await resposta.CorpoAsync();
        Assert.Equal("Joana Ribeiro Nunes", corpo.GetProperty("nome_completo").GetString());
        Assert.Equal(Planos.Ouro, corpo.GetProperty("plano_id").GetGuid());
    }

    [Fact]
    public async Task Atualizar_inexistente_deve_devolver_404()
    {
        var resposta = await Client.PutAsync($"/beneficiarios/{Guid.NewGuid()}", Http.Json(new
        {
            NomeCompleto = "Nao Existe",
            DataNascimento = "1985-03-20",
            PlanoId = Planos.Ouro,
            Status = "ATIVO"
        }));

        Assert.Equal(HttpStatusCode.NotFound, resposta.StatusCode);
    }

    [Fact]
    public async Task Atualizar_beneficiario_excluido_deve_devolver_404()
    {
        var beneficiario = (await fixture.SemearBeneficiariosAsync(1)).Single();
        await Client.DeleteAsync($"/beneficiarios/{beneficiario.Id}");

        var resposta = await Client.PutAsync($"/beneficiarios/{beneficiario.Id}", Http.Json(new
        {
            NomeCompleto = "Nao Deve Existir",
            DataNascimento = "1985-03-20",
            PlanoId = Planos.Ouro,
            Status = "ATIVO"
        }));

        Assert.Equal(HttpStatusCode.NotFound, resposta.StatusCode);
    }

    [Fact]
    public async Task Atualizar_apontando_para_plano_inexistente_deve_devolver_422()
    {
        var beneficiario = (await fixture.SemearBeneficiariosAsync(1)).Single();

        var resposta = await Client.PutAsync($"/beneficiarios/{beneficiario.Id}", Http.Json(new
        {
            NomeCompleto = "Maria Aparecida da Silva",
            DataNascimento = "1990-05-12",
            PlanoId = Planos.Inexistente,
            Status = "ATIVO"
        }));

        Assert.Equal(HttpStatusCode.UnprocessableEntity, resposta.StatusCode);
    }

    [Fact]
    public async Task Atualizar_apontando_para_plano_excluido_deve_devolver_422()
    {
        var criacao = await Client.PostAsync("/planos", Http.Json(new
        {
            Nome = "Plano Temporario",
            CodigoRegistroAns = "200006"
        }));

        var planoId = (await criacao.CorpoAsync()).GetProperty("id").GetGuid();
        await Client.DeleteAsync($"/planos/{planoId}");

        var beneficiario = (await fixture.SemearBeneficiariosAsync(1)).Single();

        var resposta = await Client.PutAsync($"/beneficiarios/{beneficiario.Id}", Http.Json(new
        {
            NomeCompleto = "Maria Aparecida da Silva",
            DataNascimento = "1990-05-12",
            PlanoId = planoId,
            Status = "ATIVO"
        }));

        Assert.Equal(HttpStatusCode.UnprocessableEntity, resposta.StatusCode);
    }

    [Fact]
    public async Task Atualizar_deve_ignorar_cpf_enviado_no_corpo()
    {
        var beneficiario = (await fixture.SemearBeneficiariosAsync(1)).Single();

        var resposta = await Client.PutAsync($"/beneficiarios/{beneficiario.Id}", Http.Json(new
        {
            NomeCompleto = "Nome Alterado",
            DataNascimento = "1985-03-20",
            PlanoId = Planos.Ouro,
            Status = "ATIVO",
            Cpf = GeradorDeCpf.Gerar(999)
        }));

        Assert.Equal(HttpStatusCode.OK, resposta.StatusCode);

        var corpo = await resposta.CorpoAsync();
        Assert.Equal(beneficiario.Cpf, corpo.GetProperty("cpf").GetString());
    }

    [Fact]
    public async Task Atualizar_sem_status_deve_devolver_400()
    {
        var beneficiario = (await fixture.SemearBeneficiariosAsync(1)).Single();

        var resposta = await Client.PutAsync($"/beneficiarios/{beneficiario.Id}", Http.Json(new
        {
            NomeCompleto = "Sem Status",
            DataNascimento = "1985-03-20",
            PlanoId = Planos.Ouro
        }));

        Assert.Equal(HttpStatusCode.BadRequest, resposta.StatusCode);
    }

    // Beneficiário INATIVO é um registro congelado: a SPEC determina que dados cadastrais
    // não podem ser alterados enquanto a situação permanecer INATIVO (409). A suíte original
    // esperava 200; ver participantes/geanvitor1/README.md, seção 2.3.
    [Fact]
    public async Task Atualizar_dados_de_beneficiario_inativo_deve_devolver_409()
    {
        var beneficiario = (await fixture.SemearBeneficiariosAsync(
            1, Planos.Bronze, "INATIVO", 500)).Single();

        var resposta = await Client.PutAsync($"/beneficiarios/{beneficiario.Id}", Http.Json(new
        {
            NomeCompleto = "Nome Corrigido do Inativo",
            DataNascimento = "1990-05-12",
            PlanoId = Planos.Bronze,
            Status = "INATIVO"
        }));

        Assert.Equal(HttpStatusCode.Conflict, resposta.StatusCode);
    }

    // A ordem de validação do PUT espelha a do POST: o corpo é validado antes do estado
    // do registro, então um corpo inválido responde 400 mesmo para beneficiário congelado.
    [Fact]
    public async Task Atualizar_inativo_com_corpo_invalido_deve_devolver_400()
    {
        var beneficiario = (await fixture.SemearBeneficiariosAsync(
            1, Planos.Bronze, "INATIVO", 503)).Single();

        var resposta = await Client.PutAsync($"/beneficiarios/{beneficiario.Id}", Http.Json(new
        {
            NomeCompleto = "X",
            DataNascimento = "1990-05-12",
            PlanoId = Planos.Bronze,
            Status = "INATIVO"
        }));

        Assert.Equal(HttpStatusCode.BadRequest, resposta.StatusCode);
    }

    [Fact]
    public async Task Atualizar_inativo_com_dados_iguais_deve_devolver_200()
    {
        var beneficiario = (await fixture.SemearBeneficiariosAsync(
            1, Planos.Bronze, "INATIVO", 501)).Single();

        // Os dados enviados são exatamente os que estão gravados: nenhuma alteração
        // cadastral é pedida, então o registro congelado não é um conflito.
        var resposta = await Client.PutAsync($"/beneficiarios/{beneficiario.Id}", Http.Json(new
        {
            NomeCompleto = beneficiario.NomeCompleto,
            DataNascimento = beneficiario.DataNascimento.ToString("yyyy-MM-dd"),
            PlanoId = Planos.Bronze,
            Status = "INATIVO"
        }));

        Assert.Equal(HttpStatusCode.OK, resposta.StatusCode);
    }

    // A mudança de status continua permitida: a mesma requisição pode reativar e ajustar
    // os dados cadastrais.
    [Fact]
    public async Task Atualizar_reativando_beneficiario_inativo_deve_devolver_200()
    {
        var beneficiario = (await fixture.SemearBeneficiariosAsync(
            1, Planos.Bronze, "INATIVO", 502)).Single();

        var resposta = await Client.PutAsync($"/beneficiarios/{beneficiario.Id}", Http.Json(new
        {
            NomeCompleto = "Nome Corrigido do Inativo",
            DataNascimento = "1990-05-12",
            PlanoId = Planos.Ouro,
            Status = "ATIVO"
        }));

        Assert.Equal(HttpStatusCode.OK, resposta.StatusCode);

        var corpo = await resposta.CorpoAsync();
        Assert.Equal("ATIVO", corpo.GetProperty("status").GetString());
        Assert.Equal("Nome Corrigido do Inativo", corpo.GetProperty("nome_completo").GetString());
    }

    // ------------------------------------------------------------------ exclusão

    [Fact]
    public async Task Excluir_deve_ser_logico_e_tirar_o_beneficiario_das_consultas()
    {
        var beneficiario = (await fixture.SemearBeneficiariosAsync(1)).Single();

        var exclusao = await Client.DeleteAsync($"/beneficiarios/{beneficiario.Id}");
        Assert.Equal(HttpStatusCode.NoContent, exclusao.StatusCode);

        var consulta = await Client.GetAsync($"/beneficiarios/{beneficiario.Id}");
        Assert.Equal(HttpStatusCode.NotFound, consulta.StatusCode);

        var listagem = await (await Client.GetAsync("/beneficiarios?pagina=1&tamanho=50")).CorpoAsync();
        Assert.Equal(0, listagem.GetProperty("total").GetInt32());

        var novaExclusao = await Client.DeleteAsync($"/beneficiarios/{beneficiario.Id}");
        Assert.Equal(HttpStatusCode.NotFound, novaExclusao.StatusCode);
    }

    [Fact]
    public async Task Cpf_de_beneficiario_excluido_deve_continuar_ocupado()
    {
        var beneficiario = (await fixture.SemearBeneficiariosAsync(1)).Single();

        await Client.DeleteAsync($"/beneficiarios/{beneficiario.Id}");

        var resposta = await Client.PostAsync("/beneficiarios", Http.Json(CorpoDeCriacao(beneficiario.Cpf)));

        Assert.Equal(HttpStatusCode.Conflict, resposta.StatusCode);
    }

    // ------------------------------------------------------------------ listagem

    [Fact]
    public async Task Listar_deve_devolver_envelope_paginado()
    {
        await fixture.SemearBeneficiariosAsync(3);

        var resposta = await Client.GetAsync("/beneficiarios?pagina=1&tamanho=10");

        Assert.Equal(HttpStatusCode.OK, resposta.StatusCode);

        var corpo = await resposta.CorpoAsync();
        Assert.Equal(3, corpo.GetProperty("dados").GetArrayLength());
        Assert.Equal(1, corpo.GetProperty("pagina").GetInt32());
        Assert.Equal(10, corpo.GetProperty("tamanho").GetInt32());
        Assert.Equal(3, corpo.GetProperty("total").GetInt32());
    }

    [Fact]
    public async Task Listar_deve_respeitar_pagina_e_tamanho()
    {
        await fixture.SemearBeneficiariosAsync(25);

        var corpo = await (await Client.GetAsync("/beneficiarios?pagina=3&tamanho=10")).CorpoAsync();

        Assert.Equal(5, corpo.GetProperty("dados").GetArrayLength());
        Assert.Equal(3, corpo.GetProperty("pagina").GetInt32());
        Assert.Equal(25, corpo.GetProperty("total").GetInt32());
    }

    [Fact]
    public async Task Listar_pagina_alem_do_total_deve_devolver_200_com_dados_vazios()
    {
        await fixture.SemearBeneficiariosAsync(3);

        var resposta = await Client.GetAsync("/beneficiarios?pagina=5&tamanho=10");

        Assert.Equal(HttpStatusCode.OK, resposta.StatusCode);

        var corpo = await resposta.CorpoAsync();
        Assert.Equal(0, corpo.GetProperty("dados").GetArrayLength());
        Assert.Equal(3, corpo.GetProperty("total").GetInt32());
    }

    [Theory]
    [InlineData("pagina=0&tamanho=10")]
    [InlineData("pagina=-1&tamanho=10")]
    [InlineData("pagina=1&tamanho=0")]
    [InlineData("pagina=1&tamanho=101")]
    [InlineData("pagina=abc&tamanho=10")]
    [InlineData("pagina=1&tamanho=abc")]
    public async Task Listar_com_paginacao_invalida_deve_devolver_400(string query)
    {
        var resposta = await Client.GetAsync($"/beneficiarios?{query}");

        Assert.Equal(HttpStatusCode.BadRequest, resposta.StatusCode);
    }

    [Fact]
    public async Task Listar_deve_combinar_os_filtros_de_status_e_plano()
    {
        await fixture.SemearBeneficiariosAsync(4, Planos.Bronze, "ATIVO", 100);
        await fixture.SemearBeneficiariosAsync(6, Planos.Bronze, "INATIVO", 200);
        await fixture.SemearBeneficiariosAsync(3, Planos.Prata, "ATIVO", 300);

        var corpo = await (await Client.GetAsync(
            $"/beneficiarios?tamanho=50&status=ATIVO&plano_id={Planos.Bronze}")).CorpoAsync();

        Assert.Equal(4, corpo.GetProperty("total").GetInt32());
        Assert.All(
            corpo.GetProperty("dados").EnumerateArray(),
            beneficiario =>
            {
                Assert.Equal("ATIVO", beneficiario.GetProperty("status").GetString());
                Assert.Equal(Planos.Bronze, beneficiario.GetProperty("plano_id").GetGuid());
            });
    }

    [Fact]
    public async Task Listar_deve_filtrar_por_status_sozinho()
    {
        await fixture.SemearBeneficiariosAsync(4, Planos.Bronze, "ATIVO", 600);
        await fixture.SemearBeneficiariosAsync(6, Planos.Bronze, "INATIVO", 700);

        var corpo = await (await Client.GetAsync("/beneficiarios?tamanho=50&status=INATIVO")).CorpoAsync();

        Assert.Equal(6, corpo.GetProperty("total").GetInt32());
        Assert.All(
            corpo.GetProperty("dados").EnumerateArray(),
            beneficiario => Assert.Equal("INATIVO", beneficiario.GetProperty("status").GetString()));
    }

    // A SPEC define o tamanho padrão como 10 quando ausente. A suíte original esperava 20;
    // ver participantes/geanvitor1/README.md, seção 2.3.
    [Fact]
    public async Task Listar_sem_informar_tamanho_deve_devolver_10_itens_por_pagina()
    {
        await fixture.SemearBeneficiariosAsync(25);

        var corpo = await (await Client.GetAsync("/beneficiarios")).CorpoAsync();

        Assert.Equal(10, corpo.GetProperty("dados").GetArrayLength());
        Assert.Equal(10, corpo.GetProperty("tamanho").GetInt32());
        Assert.Equal(25, corpo.GetProperty("total").GetInt32());
    }

    [Fact]
    public async Task Listar_deve_buscar_por_trecho_do_nome_sem_diferenciar_maiusculas()
    {
        await Client.PostAsync("/beneficiarios", Http.Json(CorpoDeCriacao("52998224725")));
        await Client.PostAsync("/beneficiarios", Http.Json(new
        {
            NomeCompleto = "Joao Carlos Souza",
            Cpf = "71428793860",
            DataNascimento = "1990-05-12",
            PlanoId = Planos.Bronze
        }));

        var corpo = await (await Client.GetAsync("/beneficiarios?busca=MARIA")).CorpoAsync();

        Assert.Equal(1, corpo.GetProperty("total").GetInt32());
        Assert.Equal(
            "Maria Aparecida da Silva",
            corpo.GetProperty("dados")[0].GetProperty("nome_completo").GetString());
    }

    [Fact]
    public async Task Listar_deve_combinar_busca_com_os_filtros()
    {
        await Client.PostAsync("/beneficiarios", Http.Json(CorpoDeCriacao("52998224725")));
        await Client.PostAsync("/beneficiarios", Http.Json(new
        {
            NomeCompleto = "Marcos Pereira",
            Cpf = "71428793860",
            DataNascimento = "1990-05-12",
            PlanoId = Planos.Prata
        }));

        var corpo = await (await Client.GetAsync(
            $"/beneficiarios?busca=ma&plano_id={Planos.Prata}")).CorpoAsync();

        Assert.Equal(1, corpo.GetProperty("total").GetInt32());
        Assert.Equal(
            "Marcos Pereira",
            corpo.GetProperty("dados")[0].GetProperty("nome_completo").GetString());
    }

    [Fact]
    public async Task Listar_com_busca_sem_resultado_deve_devolver_total_zero()
    {
        await fixture.SemearBeneficiariosAsync(3);

        var corpo = await (await Client.GetAsync("/beneficiarios?busca=naoexiste")).CorpoAsync();

        Assert.Equal(0, corpo.GetProperty("total").GetInt32());
        Assert.Equal(0, corpo.GetProperty("dados").GetArrayLength());
    }

    // ILIKE trata % e _ como coringas; a busca precisa procurar o texto literal para que
    // digitar um desses caracteres não devolva tudo.
    [Fact]
    public async Task Listar_com_porcentagem_na_busca_deve_procurar_texto_literal()
    {
        await fixture.SemearBeneficiariosAsync(3);

        var corpo = await (await Client.GetAsync("/beneficiarios?busca=%25")).CorpoAsync();

        Assert.Equal(0, corpo.GetProperty("total").GetInt32());
    }

    [Fact]
    public async Task Listar_com_underline_na_busca_deve_procurar_texto_literal()
    {
        await fixture.SemearBeneficiariosAsync(3);

        var corpo = await (await Client.GetAsync("/beneficiarios?busca=_0001")).CorpoAsync();

        Assert.Equal(0, corpo.GetProperty("total").GetInt32());
    }
}
