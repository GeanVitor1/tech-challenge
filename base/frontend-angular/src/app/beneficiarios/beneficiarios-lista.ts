import { HttpErrorResponse } from '@angular/common/http';
import { Component, inject, signal } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';

import { mensagemDeErro } from '../nucleo/api';
import { Plano } from '../planos/plano';
import { PlanoServico } from '../planos/plano-servico';
import { Beneficiario } from './beneficiario';
import { BeneficiarioFormulario } from './beneficiario-formulario';
import { BeneficiarioServico } from './beneficiario-servico';

@Component({
  selector: 'app-beneficiarios-lista',
  imports: [BeneficiarioFormulario],
  templateUrl: './beneficiarios-lista.html',
  styleUrl: './beneficiarios-lista.css'
})
export class BeneficiariosLista {
  private readonly servico = inject(BeneficiarioServico);
  private readonly planoServico = inject(PlanoServico);

  protected readonly beneficiarios = signal<Beneficiario[]>([]);
  protected readonly planos = signal<Plano[]>([]);
  protected readonly carregando = signal(true);
  protected readonly erro = signal<string | null>(null);
  protected readonly erroDeAcao = signal<string | null>(null);

  protected readonly pagina = signal(1);
  protected readonly tamanho = signal(10);
  protected readonly total = signal(0);

  protected readonly filtroStatus = signal('');
  protected readonly filtroPlano = signal('');

  protected readonly formularioAberto = signal(false);
  protected readonly editando = signal<Beneficiario | null>(null);

  constructor() {
    this.carregarPlanos();
    this.carregar();
  }

  protected carregarPlanos(): void {
    // Os planos alimentam o filtro, o formulário e o nome do plano na tabela.
    this.planoServico
      .listar()
      .pipe(takeUntilDestroyed())
      .subscribe({
        next: (planos) => this.planos.set(planos),
        error: (resposta: HttpErrorResponse) => {
          this.erroDeAcao.set(`Não foi possível carregar os planos: ${mensagemDeErro(resposta)}`);
        }
      });
  }

  protected carregar(): void {
    this.carregando.set(true);
    this.erro.set(null);

    this.servico
      .listar({
        pagina: this.pagina(),
        tamanho: this.tamanho(),
        status: this.filtroStatus() || undefined,
        planoId: this.filtroPlano() || undefined
      })
      .pipe(takeUntilDestroyed())
      .subscribe({
        next: (envelope) => {
          this.beneficiarios.set(envelope.dados);
          this.total.set(envelope.total);
          this.carregando.set(false);
        },
        error: (resposta: HttpErrorResponse) => {
          this.erro.set(mensagemDeErro(resposta));
          this.carregando.set(false);
        }
      });
  }

  // Aplicar filtro volta para a primeira página: a leitura é sobre o conjunto filtrado.
  protected aplicarFiltros(): void {
    this.pagina.set(1);
    this.carregar();
  }

  protected irPara(paginaNova: number): void {
    this.pagina.set(paginaNova);
    this.carregar();
  }

  protected aoMudarTamanho(tamanhoNovo: string): void {
    this.tamanho.set(Number(tamanhoNovo));
    this.pagina.set(1);
    this.carregar();
  }

  protected selecao(evento: Event): string {
    return (evento.target as HTMLSelectElement).value;
  }

  protected nomeDoPlano(planoId: string): string {
    return this.planos().find((plano) => plano.id === planoId)?.nome ?? '—';
  }

  protected totalDePaginas(): number {
    return Math.max(1, Math.ceil(this.total() / this.tamanho()));
  }

  protected abrirCadastro(): void {
    this.editando.set(null);
    this.formularioAberto.set(true);
  }

  protected abrirEdicao(beneficiario: Beneficiario): void {
    this.editando.set(beneficiario);
    this.formularioAberto.set(true);
  }

  protected fecharFormulario(): void {
    this.formularioAberto.set(false);
    this.editando.set(null);
  }

  protected aoSalvar(): void {
    this.fecharFormulario();
    this.carregar();
  }

  protected excluir(beneficiario: Beneficiario): void {
    this.erroDeAcao.set(null);

    if (!window.confirm(`Excluir ${beneficiario.nome_completo}?`)) {
      return;
    }

    // O item só sai da lista depois da resposta de sucesso; se o DELETE falhar, ele
    // permanece e o motivo aparece na tela.
    this.servico
      .excluir(beneficiario.id)
      .pipe(takeUntilDestroyed())
      .subscribe({
        next: () => this.carregar(),
        error: (resposta: HttpErrorResponse) => {
          this.erroDeAcao.set(mensagemDeErro(resposta));
        }
      });
  }
}
