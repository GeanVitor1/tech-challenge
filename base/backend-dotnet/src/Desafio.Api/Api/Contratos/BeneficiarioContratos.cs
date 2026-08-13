using Desafio.Api.Aplicacao;
using Desafio.Api.Dominio;

namespace Desafio.Api.Api.Contratos;

/// <summary>
/// Corpo aceito no POST /beneficiarios. Os campos id, status e data_cadastro não fazem parte
/// do contrato: são definidos pelo servidor e um envio do cliente não tem efeito.
/// </summary>
public sealed record BeneficiarioRequest(
    string? NomeCompleto,
    string? Cpf,
    DateOnly? DataNascimento,
    Guid? PlanoId);

/// <summary>
/// Corpo aceito no PUT /beneficiarios/{id}. O CPF não é alterável e por isso não faz parte
/// do contrato: quando enviado, é ignorado.
/// </summary>
public sealed record BeneficiarioAtualizacaoRequest(
    string? NomeCompleto,
    DateOnly? DataNascimento,
    Guid? PlanoId,
    StatusBeneficiario? Status);

public sealed record BeneficiarioResponse(
    Guid Id,
    string NomeCompleto,
    string Cpf,
    DateOnly DataNascimento,
    StatusBeneficiario Status,
    Guid PlanoId,
    DateTime DataCadastro)
{
    public static BeneficiarioResponse De(Beneficiario beneficiario) =>
        new(
            beneficiario.Id,
            beneficiario.NomeCompleto,
            beneficiario.Cpf,
            beneficiario.DataNascimento,
            beneficiario.Status,
            beneficiario.PlanoId,
            beneficiario.DataCadastro);
}

public sealed record ListaBeneficiariosResponse(
    IReadOnlyList<BeneficiarioResponse> Dados,
    int Pagina,
    int Tamanho,
    int Total)
{
    public static ListaBeneficiariosResponse De(
        ListaDeBeneficiarios lista) =>
        new(
            lista.Dados.Select(BeneficiarioResponse.De).ToList(),
            lista.Pagina,
            lista.Tamanho,
            lista.Total);
}
