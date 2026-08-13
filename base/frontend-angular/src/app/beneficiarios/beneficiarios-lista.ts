import { HttpErrorResponse } from '@angular/common/http';
import { Component, DestroyRef, HostListener, inject, signal } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { Subject, debounceTime, distinctUntilChanged } from 'rxjs';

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
  private readonly destruir = inject(DestroyRef);

  protected readonly beneficiarios = signal<Beneficiario[]>([]);
  protected readonly planos = signal<Plano[]>([]);
  protected readonly carregando = signal(true);
  protected readonly erro = signal<string | null>(null);
  protected readonly erroDeAcao = signal<string | null>(null);

  protected readonly pagina = signal(1);
  protected readonly tamanho = signal(10);
  protected readonly total = signal(0);
  protected readonly ativos = signal<number | null>(null);
  protected readonly inativos = signal<number | null>(null);

  protected readonly filtroStatus = signal('');
  protected readonly filtroPlano = signal('');
  protected readonly buscaDigitada = signal('');
  protected readonly filtroBusca = signal('');

  private readonly buscaDebounce = new Subject<string>();

  protected readonly formularioAberto = signal(false);
  protected readonly editando = signal<Beneficiario | null>(null);
  protected readonly exclusao = signal<Beneficiario | null>(null);
  protected readonly excluindo = signal(false);

  protected readonly aviso = signal<{ texto: string; tipo: 'sucesso' | 'erro' } | null>(null);

  private temporizadorAviso: number | undefined;

  constructor() {
    this.carregarPlanos();
    this.carregar();
    this.carregarSituacoes();

    // A busca dispara a listagem 400ms após o usuário parar de digitar, evitando uma
    // requisição por tecla; valores repetidos (mesma busca) não disparam nova consulta.
    this.buscaDebounce
      .pipe(
        debounceTime(400),
        distinctUntilChanged(),
        takeUntilDestroyed(this.destruir)
      )
      .subscribe((busca) => {
        this.filtroBusca.set(busca.trim());
        this.pagina.set(1);
        this.carregar();
      });
  }

  protected carregarPlanos(): void {
    this.planoServico
      .listar()
      .pipe(takeUntilDestroyed(this.destruir))
      .subscribe({
        next: (planos) => this.planos.set(planos),
        error: (resposta: HttpErrorResponse) => {
          this.erroDeAcao.set(`Não foi possível carregar os planos: ${mensagemDeErro(resposta)}`);
        }
      });
  }

  // Os totais por situação alimentam os cartões de resumo. Uma falha aqui não bloqueia a
  // tela: os cartões ficam com "—" e a listagem continua funcionando.
  protected carregarSituacoes(): void {
    this.servico
      .listar({ pagina: 1, tamanho: 1, status: 'ATIVO' })
      .pipe(takeUntilDestroyed(this.destruir))
      .subscribe({
        next: (envelope) => this.ativos.set(envelope.total),
        error: () => this.ativos.set(null)
      });

    this.servico
      .listar({ pagina: 1, tamanho: 1, status: 'INATIVO' })
      .pipe(takeUntilDestroyed(this.destruir))
      .subscribe({
        next: (envelope) => this.inativos.set(envelope.total),
        error: () => this.inativos.set(null)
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
        planoId: this.filtroPlano() || undefined,
        busca: this.filtroBusca() || undefined
      })
      .pipe(takeUntilDestroyed(this.destruir))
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

  protected aplicarFiltros(): void {
    this.pagina.set(1);
    this.carregar();
  }

  protected limparFiltros(): void {
    this.filtroStatus.set('');
    this.filtroPlano.set('');
    this.buscaDigitada.set('');
    this.filtroBusca.set('');
    this.pagina.set(1);
    this.carregar();
  }

  protected temFiltroAtivo(): boolean {
    return this.filtroStatus() !== '' || this.filtroPlano() !== '' || this.filtroBusca() !== '';
  }

  protected aoDigitarBusca(evento: Event): void {
    const valor = (evento.target as HTMLInputElement).value;

    this.buscaDigitada.set(valor);
    this.buscaDebounce.next(valor);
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
    return this.planos().find((plano) => plano.id === planoId)?.nome ?? 'Plano removido';
  }

  protected totalDePaginas(): number {
    return Math.max(1, Math.ceil(this.total() / this.tamanho()));
  }

  // Janela de até 7 botões de página, mantendo a página atual centralizada.
  protected paginas(): number[] {
    const total = this.totalDePaginas();

    if (total <= 7) {
      return Array.from({ length: total }, (_, indice) => indice + 1);
    }

    const inicio = Math.max(1, Math.min(this.pagina() - 3, total - 6));
    return Array.from({ length: 7 }, (_, indice) => inicio + indice);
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

  @HostListener('document:keydown.escape')
  protected fecharAoPressionarEscape(): void {
    if (this.exclusao()) {
      this.fecharConfirmacaoExclusao();
    } else if (this.formularioAberto()) {
      this.fecharFormulario();
    }
  }

  protected aoSalvar(): void {
    const eraEdicao = this.editando() !== null;

    this.fecharFormulario();
    this.mostrarAviso(
      eraEdicao ? 'Beneficiário atualizado com sucesso.' : 'Beneficiário cadastrado com sucesso.',
      'sucesso'
    );
    this.carregar();
    this.carregarSituacoes();
  }

  protected abrirConfirmacaoExclusao(beneficiario: Beneficiario): void {
    this.erroDeAcao.set(null);
    this.exclusao.set(beneficiario);
  }

  protected fecharConfirmacaoExclusao(): void {
    this.exclusao.set(null);
    this.excluindo.set(false);
  }

  protected confirmarExclusao(): void {
    const beneficiario = this.exclusao();
    if (!beneficiario || this.excluindo()) {
      return;
    }

    this.excluindo.set(true);

    // O item só sai da lista depois da resposta de sucesso; se o DELETE falhar, ele
    // permanece e o motivo aparece na tela.
    this.servico
      .excluir(beneficiario.id)
      .pipe(takeUntilDestroyed(this.destruir))
      .subscribe({
        next: () => {
          this.fecharConfirmacaoExclusao();
          this.mostrarAviso('Beneficiário excluído.', 'sucesso');
          this.carregar();
          this.carregarSituacoes();
        },
        error: (resposta: HttpErrorResponse) => {
          this.excluindo.set(false);
          this.erroDeAcao.set(mensagemDeErro(resposta));
          this.mostrarAviso(mensagemDeErro(resposta), 'erro');
        }
      });
  }

  private mostrarAviso(texto: string, tipo: 'sucesso' | 'erro'): void {
    window.clearTimeout(this.temporizadorAviso);
    this.aviso.set({ texto, tipo });
    this.temporizadorAviso = window.setTimeout(() => this.aviso.set(null), 3600);
  }

  protected iniciais(nome: string): string {
    const partes = nome.trim().split(/\s+/).filter(Boolean);
    const primeira = partes[0]?.[0] ?? '';
    const ultima = partes.length > 1 ? partes[partes.length - 1][0] : '';
    return (primeira + ultima).toUpperCase();
  }

  protected cpfFormatado(cpf: string): string {
    const digitos = cpf.replace(/\D/g, '');
    return digitos.length === 11
      ? `${digitos.slice(0, 3)}.${digitos.slice(3, 6)}.${digitos.slice(6, 9)}-${digitos.slice(9)}`
      : cpf;
  }

  protected dataFormatada(iso: string): string {
    const [ano, mes, dia] = iso.split('-');
    return ano && mes && dia ? `${dia}/${mes}/${ano}` : iso;
  }
}
