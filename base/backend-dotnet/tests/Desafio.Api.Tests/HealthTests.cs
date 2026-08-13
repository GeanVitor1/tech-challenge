using System.Net;

namespace Desafio.Api.Tests;

[Collection(ColecaoDaApi.Nome)]
public class HealthTests(ApiFixture fixture)
{
    private HttpClient Client => fixture.Client;

    // O caso 200 já é coberto em PlanosTests (Health_deve_reportar_aplicacao_e_banco_
    // disponiveis); aqui fica o caso oposto, com o banco fora do ar.
    [Fact]
    public async Task Health_deve_devolver_503_quando_o_banco_estiver_indisponivel()
    {
        await fixture.PausarBancoAsync();

        try
        {
            var resposta = await Client.GetAsync("/health");

            Assert.Equal(HttpStatusCode.ServiceUnavailable, resposta.StatusCode);
        }
        finally
        {
            await fixture.RetomarBancoAsync();
        }
    }
}
