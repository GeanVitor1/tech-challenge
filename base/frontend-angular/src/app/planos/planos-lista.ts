import { HttpErrorResponse } from '@angular/common/http';
import { DestroyRef, Component, inject, signal } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';

import { mensagemDeErro } from '../nucleo/api';
import { Plano } from './plano';
import { PlanoServico } from './plano-servico';

@Component({
  selector: 'app-planos-lista',
  templateUrl: './planos-lista.html',
  styleUrl: './planos-lista.css'
})
export class PlanosLista {
  private readonly servico = inject(PlanoServico);
  private readonly destruir = inject(DestroyRef);

  protected readonly planos = signal<Plano[]>([]);
  protected readonly carregando = signal(true);
  protected readonly erro = signal<string | null>(null);

  constructor() {
    this.carregar();
  }

  protected carregar(): void {
    this.carregando.set(true);
    this.erro.set(null);

    // takeUntilDestroyed com o DestroyRef explícito cancela a inscrição quando o
    // componente sai da tela — e funciona também em chamadas fora do contexto de injeção
    // (o clique em "Atualizar"), onde takeUntilDestroyed() sem argumento lançaria erro.
    this.servico
      .listar()
      .pipe(takeUntilDestroyed(this.destruir))
      .subscribe({
        next: (planos) => {
          this.planos.set(planos);
          this.carregando.set(false);
        },
        error: (resposta: HttpErrorResponse) => {
          this.erro.set(mensagemDeErro(resposta));
          this.carregando.set(false);
        }
      });
  }
}
