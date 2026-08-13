export type SituacaoBeneficiario = 'ATIVO' | 'INATIVO';

export interface Beneficiario {
  id: string;
  nome_completo: string;
  cpf: string;
  data_nascimento: string;
  status: SituacaoBeneficiario;
  plano_id: string;
  data_cadastro: string;
}

/** Envelope paginado devolvido por GET /beneficiarios. */
export interface EnvelopeBeneficiarios {
  dados: Beneficiario[];
  pagina: number;
  tamanho: number;
  total: number;
}

/** Campos aceitos no cadastro (POST /beneficiarios). */
export interface BeneficiarioNovo {
  nome_completo: string;
  cpf: string;
  data_nascimento: string;
  plano_id: string;
}

/** Campos aceitos na edição (PUT /beneficiarios/{id}). O CPF não é alterável. */
export interface BeneficiarioAtualizacao {
  nome_completo: string;
  data_nascimento: string;
  plano_id: string;
  status: SituacaoBeneficiario;
}
