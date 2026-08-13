using System.Text.RegularExpressions;

namespace Desafio.Api.Dominio;

public static partial class CpfValidator
{
    public static bool EhValido(string? cpf)
    {
        if (cpf is null || !Formato().IsMatch(cpf))
        {
            return false;
        }

        if (cpf.Distinct().Count() == 1)
        {
            return false;
        }

        var digitos = cpf.Select(c => c - '0').ToArray();

        return CalcularDigito(digitos, 10) == digitos[9] &&
               CalcularDigito(digitos, 11) == digitos[10];
    }

    private static int CalcularDigito(IReadOnlyList<int> digitos, int pesoInicial)
    {
        var soma = 0;

        for (var i = 0; i < pesoInicial - 1; i++)
        {
            soma += digitos[i] * (pesoInicial - i);
        }

        var resto = soma * 10 % 11;

        return resto == 10 ? 0 : resto;
    }

    [GeneratedRegex("^[0-9]{11}$")]
    private static partial Regex Formato();
}
