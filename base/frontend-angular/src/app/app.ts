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

  protected selecionar(secao: Secao): void {
    this.secao.set(secao);
  }
}
