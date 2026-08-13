using Desafio.Api.Dominio;
using Desafio.Api.Infraestrutura;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace Desafio.Api.Aplicacao;

public class BeneficiarioServico(AppDbContext db)
{
    private const string CodigoViolacaoDeUnicidade = "23505";

    public async Task<ListaDeBeneficiarios> ListarAsync(
        int pagina,
        int tamanho,
        StatusBeneficiario? status,
        Guid? planoId,
        string? busca,
        CancellationToken cancellationToken)
    {
        var detalhes = new List<DetalheErro>();

        if (pagina < 1)
        {
            detalhes.Add(new DetalheErro("pagina", "invalido"));
        }

        if (tamanho is < 1 or > 100)
        {
            detalhes.Add(new DetalheErro("tamanho", "invalido"));
        }

        if (detalhes.Count > 0)
        {
            throw new ValidacaoException("Parâmetros de paginação inválidos", detalhes);
        }

        var consulta = db.Beneficiarios.AsNoTracking();

        if (!string.IsNullOrWhiteSpace(busca))
        {
            // ILIKE trata % e _ como coringas; o escape torna a busca literal para que
            // digitar "%" ou "_" procure exatamente esse texto em vez de tudo.
            var termo = EscaparCoringas(busca.Trim());
            consulta = consulta.Where(
                b => EF.Functions.ILike(b.NomeCompleto, $"%{termo}%", "\\"));
        }

        if (status is not null)
        {
            consulta = consulta.Where(b => b.Status == status);
        }

        if (planoId is not null)
        {
            consulta = consulta.Where(b => b.PlanoId == planoId);
        }

        // Total da página é fixo em duas consultas (contagem + página), qualquer que seja o
        // tamanho da página: o tempo de resposta não cresce com a quantidade de registros.
        var total = await consulta.CountAsync(cancellationToken);

        // Ordenação estável: data de cadastro desempata por Id, garantindo que percorrer
        // todas as páginas devolve cada registro exatamente uma vez.
        var dados = await consulta
            .OrderByDescending(b => b.DataCadastro)
            .ThenBy(b => b.Id)
            .Skip((pagina - 1) * tamanho)
            .Take(tamanho)
            .ToListAsync(cancellationToken);

        return new ListaDeBeneficiarios(dados, pagina, tamanho, total);
    }

    public async Task<Beneficiario> ObterAsync(Guid id, CancellationToken cancellationToken)
    {
        return await db.Beneficiarios.FirstOrDefaultAsync(b => b.Id == id, cancellationToken)
               ?? throw new NaoEncontradoException("Beneficiário não encontrado");
    }

    public async Task<Beneficiario> CriarAsync(
        BeneficiarioDadosDeCriacao dados,
        CancellationToken cancellationToken)
    {
        var beneficiario = new Beneficiario(
            dados.NomeCompleto,
            dados.Cpf,
            dados.DataNascimento,
            dados.PlanoId);

        // O domínio já garantiu o plano preenchido; a entidade expõe o valor validado.
        await GarantirPlanoExistenteAsync(beneficiario.PlanoId, cancellationToken);
        await GarantirCpfLivreAsync(beneficiario.Cpf, cancellationToken);

        db.Beneficiarios.Add(beneficiario);
        await SalvarAsync(cancellationToken);

        return beneficiario;
    }

    public async Task<Beneficiario> AtualizarAsync(
        Guid id,
        BeneficiarioDadosDeAtualizacao dados,
        CancellationToken cancellationToken)
    {
        var beneficiario = await ObterAsync(id, cancellationToken);

        // A comparação com o estado atual precisa acontecer antes de o DefinirDados
        // sobrescrever os campos do registro.
        var estavaCongelado = beneficiario.EstahCongelado;
        var mudaDadosCadastrais = AlteraDadosCadastrais(beneficiario, dados);

        // Ordem de validação igual à da criação: corpo inválido primeiro (400), depois o
        // vínculo com o plano (422) e por último o conflito de registro congelado (409).
        beneficiario.DefinirDados(
            dados.NomeCompleto,
            dados.DataNascimento,
            dados.PlanoId,
            dados.Status);

        // O domínio recusa plano_id ausente (400); aqui só há o que verificar quando o
        // campo veio preenchido, e um plano inexistente (incluindo excluído) é 422.
        if (dados.PlanoId is not null)
        {
            await GarantirPlanoExistenteAsync(dados.PlanoId.Value, cancellationToken);
        }

        // Registro congelado: dados cadastrais só podem mudar se a mesma requisição reativa
        // o beneficiário. Manter INATIVO e enviar dados diferentes é conflito.
        if (estavaCongelado &&
            dados.Status != StatusBeneficiario.ATIVO &&
            mudaDadosCadastrais)
        {
            throw new ConflitoException(
                "Beneficiário inativo tem dados congelados",
                [new DetalheErro("status", "congelado")]);
        }

        await SalvarAsync(cancellationToken);

        return beneficiario;
    }

    public async Task ExcluirAsync(Guid id, CancellationToken cancellationToken)
    {
        var beneficiario = await ObterAsync(id, cancellationToken);

        beneficiario.Excluir();
        await SalvarAsync(cancellationToken);
    }

    private static string EscaparCoringas(string valor) =>
        valor
            .Replace("\\", "\\\\")
            .Replace("%", "\\%")
            .Replace("_", "\\_");

    private static bool AlteraDadosCadastrais(
        Beneficiario atual,
        BeneficiarioDadosDeAtualizacao dados) =>
        dados.NomeCompleto is not null && dados.NomeCompleto.Trim() != atual.NomeCompleto ||
        dados.DataNascimento is not null && dados.DataNascimento != atual.DataNascimento ||
        dados.PlanoId is not null && dados.PlanoId != atual.PlanoId;

    // Plano excluído logicamente conta como inexistente para o vínculo: a consulta respeita
    // o query filter e o plano excluído não é encontrado.
    private async Task GarantirPlanoExistenteAsync(Guid planoId, CancellationToken cancellationToken)
    {
        var existe = await db.Planos.AnyAsync(p => p.Id == planoId, cancellationToken);

        if (!existe)
        {
            throw new NaoProcessavelException(
                "Plano não encontrado",
                [new DetalheErro("plano_id", "inexistente")]);
        }
    }

    // CPF de excluído continua ocupado, por isso a verificação ignora o query filter.
    private async Task GarantirCpfLivreAsync(string cpf, CancellationToken cancellationToken)
    {
        var existe = await db.Beneficiarios
            .IgnoreQueryFilters()
            .AnyAsync(b => b.Cpf == cpf, cancellationToken);

        if (existe)
        {
            throw new ConflitoException(
                "Já existe beneficiário com esse CPF",
                [new DetalheErro("cpf", "duplicado")]);
        }
    }

    // A verificação acima não elimina a corrida entre duas requisições simultâneas.
    // A garantia real é o índice único no banco; aqui a violação vira 409.
    private async Task SalvarAsync(CancellationToken cancellationToken)
    {
        try
        {
            await db.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException excecao) when (EhViolacaoDeUnicidade(excecao))
        {
            throw new ConflitoException(
                "Já existe beneficiário com esse CPF",
                [new DetalheErro("cpf", "duplicado")]);
        }
    }

    private static bool EhViolacaoDeUnicidade(DbUpdateException excecao) =>
        excecao.InnerException is PostgresException postgres &&
        postgres.SqlState == CodigoViolacaoDeUnicidade;
}

public sealed record BeneficiarioDadosDeCriacao(
    string? NomeCompleto,
    string? Cpf,
    DateOnly? DataNascimento,
    Guid? PlanoId);

public sealed record BeneficiarioDadosDeAtualizacao(
    string? NomeCompleto,
    DateOnly? DataNascimento,
    Guid? PlanoId,
    StatusBeneficiario? Status);

public sealed record ListaDeBeneficiarios(
    IReadOnlyList<Beneficiario> Dados,
    int Pagina,
    int Tamanho,
    int Total);
