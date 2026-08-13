namespace Desafio.Api.Dominio;

public enum StatusBeneficiario
{
    ATIVO,
    INATIVO
}

public class Beneficiario
{
    private Beneficiario()
    {
    }

    public Beneficiario(string? nomeCompleto, string? cpf, DateOnly? dataNascimento, Guid? planoId)
    {
        Id = Guid.NewGuid();
        DataCadastro = DateTime.UtcNow;
        Status = StatusBeneficiario.ATIVO;
        DefinirCpf(cpf);
        DefinirDados(nomeCompleto, dataNascimento, planoId, Status);
    }

    public Guid Id { get; private set; }

    public string NomeCompleto { get; private set; } = null!;

    public string Cpf { get; private set; } = null!;

    public DateOnly DataNascimento { get; private set; }

    public StatusBeneficiario Status { get; private set; }

    public Guid PlanoId { get; private set; }

    public Plano? Plano { get; set; }

    public DateTime DataCadastro { get; private set; }

    public DateTime? ExcluidoEm { get; private set; }

    /// <summary>
    /// Beneficiário INATIVO é um registro congelado: dados cadastrais não podem ser
    /// alterados, apenas a situação pode mudar (para reativação).
    /// </summary>
    public bool EstahCongelado => Status == StatusBeneficiario.INATIVO;

    public void DefinirDados(
        string? nomeCompleto,
        DateOnly? dataNascimento,
        Guid? planoId,
        StatusBeneficiario? status)
    {
        var detalhes = new List<DetalheErro>();

        if (status is null)
        {
            detalhes.Add(new DetalheErro("status", "obrigatorio"));
        }

        var nome = nomeCompleto?.Trim() ?? string.Empty;

        if (nome.Length == 0)
        {
            detalhes.Add(new DetalheErro("nome_completo", "obrigatorio"));
        }
        else if (nome.Length is < 3 or > 120)
        {
            detalhes.Add(new DetalheErro("nome_completo", "tamanho_invalido"));
        }

        if (dataNascimento is null)
        {
            detalhes.Add(new DetalheErro("data_nascimento", "obrigatorio"));
        }
        else if (dataNascimento >= DateOnly.FromDateTime(DateTime.UtcNow))
        {
            detalhes.Add(new DetalheErro("data_nascimento", "futura"));
        }

        if (planoId is null)
        {
            detalhes.Add(new DetalheErro("plano_id", "obrigatorio"));
        }

        if (detalhes.Count > 0)
        {
            throw new ValidacaoException("Dados do beneficiário inválidos", detalhes);
        }

        NomeCompleto = nome;
        DataNascimento = dataNascimento!.Value;
        PlanoId = planoId!.Value;
        Status = status!.Value;
    }

    private void DefinirCpf(string? cpf)
    {
        var valor = cpf?.Trim() ?? string.Empty;

        var regra = valor.Length == 0
            ? "obrigatorio"
            : !CpfValidator.EhValido(valor)
                ? "cpf_invalido"
                : null;

        if (regra is not null)
        {
            throw new ValidacaoException(
                "Dados do beneficiário inválidos",
                [new DetalheErro("cpf", regra)]);
        }

        Cpf = valor;
    }

    public void Excluir() => ExcluidoEm = DateTime.UtcNow;
}
