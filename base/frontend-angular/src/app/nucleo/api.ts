import { HttpErrorResponse } from '@angular/common/http';
import { InjectionToken } from '@angular/core';

/**
 * Endereço da API. Fica em um token de injeção, e não escrito direto no serviço, para que dê
 * para trocar em teste e em outro ambiente sem mexer no código que consome.
 */
export const API_BASE = new InjectionToken<string>('API_BASE');

export const API_BASE_PADRAO = 'http://localhost:9999';

/** Formato do corpo de erro devolvido pela API. */
export interface ErroDaApi {
  erro: string;
  mensagem: string;
  detalhes: { campo: string; regra: string }[];
}

/**
 * Traduz a resposta de erro da API em uma frase para a tela.
 *
 * A API sempre devolve `{ erro, mensagem, detalhes }`, então dá para aproveitar o campo
 * recusado em vez de mostrar um "algo deu errado" genérico. As regras do contrato são
 * traduzidas para frases compreensíveis; o que não tiver tradução cai no formato cru
 * `campo (regra)`.
 */
export function mensagemDeErro(resposta: HttpErrorResponse): string {
  if (resposta.status === 0) {
    return 'Não foi possível falar com a API. Confira se ela está no ar.';
  }

  const corpo = resposta.error as ErroDaApi | null;

  if (!corpo?.mensagem) {
    return `A API respondeu ${resposta.status}.`;
  }

  if (corpo.detalhes?.length) {
    const campos = corpo.detalhes
      .map((d) => traduzir(d.campo, d.regra))
      .join('; ');

    return `${corpo.mensagem}: ${campos}`;
  }

  return corpo.mensagem;
}

/** Traduz um par campo/regra do contrato de erro em uma frase compreensível. */
function traduzir(campo: string, regra: string): string {
  const rotulo = ROTULOS_DE_CAMPO[campo] ?? campo;
  const texto = TEXTOS_DE_REGRA[regra];

  if (!texto) {
    return `${rotulo} (${regra})`;
  }

  return `${rotulo} ${texto}`;
}

const ROTULOS_DE_CAMPO: Record<string, string> = {
  nome_completo: 'Nome completo',
  cpf: 'CPF',
  data_nascimento: 'Data de nascimento',
  plano_id: 'Plano',
  status: 'Situação',
  nome: 'Nome do plano',
  codigo_registro_ans: 'Código ANS',
  pagina: 'Página',
  tamanho: 'Tamanho da página'
};

const TEXTOS_DE_REGRA: Record<string, string> = {
  obrigatorio: 'é obrigatório.',
  tamanho_invalido: 'está com tamanho inválido.',
  formato_invalido: 'está com formato inválido.',
  cpf_invalido: 'é inválido.',
  futura: 'precisa ser uma data no passado.',
  duplicado: 'já está em uso.',
  inexistente: 'não existe.',
  congelado: 'está congelado para alteração; apenas a situação pode mudar.',
  invalido: 'é inválido.'
};
