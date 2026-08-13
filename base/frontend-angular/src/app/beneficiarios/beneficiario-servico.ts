import { HttpClient, HttpParams } from '@angular/common/http';
import { Injectable, inject } from '@angular/core';
import { Observable } from 'rxjs';

import { API_BASE } from '../nucleo/api';
import { Beneficiario, BeneficiarioAtualizacao, BeneficiarioNovo, EnvelopeBeneficiarios } from './beneficiario';

export interface FiltrosBeneficiarios {
  pagina: number;
  tamanho: number;
  status?: string;
  planoId?: string;
  busca?: string;
}

/**
 * Todo acesso à API passa por um serviço. Componente não chama HttpClient direto.
 */
@Injectable({ providedIn: 'root' })
export class BeneficiarioServico {
  private readonly http = inject(HttpClient);
  private readonly base = inject(API_BASE);

  listar(filtros: FiltrosBeneficiarios): Observable<EnvelopeBeneficiarios> {
    let params = new HttpParams()
      .set('pagina', filtros.pagina)
      .set('tamanho', filtros.tamanho);

    if (filtros.status) {
      params = params.set('status', filtros.status);
    }

    if (filtros.planoId) {
      params = params.set('plano_id', filtros.planoId);
    }

    if (filtros.busca) {
      params = params.set('busca', filtros.busca);
    }

    return this.http.get<EnvelopeBeneficiarios>(`${this.base}/beneficiarios`, { params });
  }

  criar(dados: BeneficiarioNovo): Observable<Beneficiario> {
    return this.http.post<Beneficiario>(`${this.base}/beneficiarios`, dados);
  }

  atualizar(id: string, dados: BeneficiarioAtualizacao): Observable<Beneficiario> {
    return this.http.put<Beneficiario>(`${this.base}/beneficiarios/${id}`, dados);
  }

  excluir(id: string): Observable<void> {
    return this.http.delete<void>(`${this.base}/beneficiarios/${id}`);
  }
}
