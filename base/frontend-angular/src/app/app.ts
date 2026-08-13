import { Component, signal } from '@angular/core';

import { BeneficiariosLista } from './beneficiarios/beneficiarios-lista';
import { PlanosLista } from './planos/planos-lista';

type Secao = 'beneficiarios' | 'planos';

@Component({
  selector: 'app-root',
  imports: [PlanosLista, BeneficiariosLista],
  templateUrl: './app.html',
  styleUrl: './app.css'
})
export class App {
  protected readonly secao = signal<Secao>('beneficiarios');

  protected readonly recolhida = signal(false);

  protected readonly temaEscuro = signal(localStorage.getItem('tema') === 'escuro');

  constructor() {
    this.aplicarTema();
  }

  protected selecionar(secao: Secao): void {
    this.secao.set(secao);
  }

  protected alternarLateral(): void {
    this.recolhida.update((valor) => !valor);
  }

  protected alternarTema(): void {
    this.temaEscuro.update((valor) => !valor);
    this.aplicarTema();
  }

  private aplicarTema(): void {
    const tema = this.temaEscuro() ? 'escuro' : 'claro';
    document.documentElement.setAttribute('data-tema', tema);
    localStorage.setItem('tema', tema);
  }
}
