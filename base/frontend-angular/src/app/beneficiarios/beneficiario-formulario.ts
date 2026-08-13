import { HttpErrorResponse } from '@angular/common/http';
import { Component, effect, inject, input, output, signal } from '@angular/core';
import {
  AbstractControl,
  FormControl,
  FormGroup,
  ReactiveFormsModule,
  ValidationErrors,
  Validators
} from '@angular/forms';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';

import { mensagemDeErro } from '../nucleo/api';
import { Plano } from '../planos/plano';
import { Beneficiario, SituacaoBeneficiario } from './beneficiario';
import { BeneficiarioServico } from './beneficiario-servico';

/** Data de nascimento precisa ser passada (anterior a hoje). */
function dataNoPassado(controle: AbstractControl): ValidationErrors | null {
  const valor = controle.value as string | null;

  if (!valor) {
    return null;
  }

  const hoje = new Date();
  hoje.setHours(0, 0, 0, 0);

  const data = new Date(`${valor}T00:00:00`);

  if (Number.isNaN(data.getTime()) || data >= hoje) {
    return { dataNoPassado: true };
  }

  return null;
}

@Component({
  selector: 'app-beneficiario-formulario',
  imports: [ReactiveFormsModule],
  templateUrl: './beneficiario-formulario.html',
  styleUrl: './beneficiario-formulario.css'
})
export class BeneficiarioFormulario {
  private readonly servico = inject(BeneficiarioServico);

  /** Beneficiário em edição; null quando é cadastro. */
  readonly beneficiario = input<Beneficiario | null>(null);

  readonly planos = input<Plano[]>([]);

  readonly salvo = output<void>();
  readonly cancelado = output<void>();

  protected readonly enviando = signal(false);
  protected readonly erro = signal<string | null>(null);

  protected readonly formulario = new FormGroup({
    nome_completo: new FormControl('', [
      Validators.required,
      Validators.minLength(3),
      Validators.maxLength(120)
    ]),
    cpf: new FormControl('', [Validators.required, Validators.pattern(/^\d{11}$/)]),
    data_nascimento: new FormControl('', [Validators.required, dataNoPassado]),
    plano_id: new FormControl('', [Validators.required]),
    status: new FormControl<SituacaoBeneficiario>('ATIVO', [Validators.required])
  });

  constructor() {
    // O mesmo formulário serve para cadastro e edição: quando um beneficiário entra em
    // edição, os campos são preenchidos e o CPF é travado (não é alterável).
    effect(() => {
      const beneficiario = this.beneficiario();

      if (!beneficiario) {
        this.formulario.reset({
          nome_completo: '',
          cpf: '',
          data_nascimento: '',
          plano_id: '',
          status: 'ATIVO'
        });
        this.formulario.controls.cpf.enable();
        return;
      }

      this.formulario.patchValue({
        nome_completo: beneficiario.nome_completo,
        cpf: beneficiario.cpf,
        data_nascimento: beneficiario.data_nascimento,
        plano_id: beneficiario.plano_id,
        status: beneficiario.status
      });
      this.formulario.controls.cpf.disable();
    });
  }

  protected ehEdicao(): boolean {
    return this.beneficiario() !== null;
  }

  protected salvar(): void {
    if (this.formulario.invalid) {
      this.formulario.markAllAsTouched();
      return;
    }

    this.enviando.set(true);
    this.erro.set(null);

    const valores = this.formulario.getRawValue();
    const beneficiario = this.beneficiario();

    // O formulário foi validado acima; os campos obrigatórios têm valor aqui.
    const nomeCompleto = valores.nome_completo!.trim();
    const dataNascimento = valores.data_nascimento!;
    const planoId = valores.plano_id!;

    const requisicao = beneficiario
      ? this.servico.atualizar(beneficiario.id, {
          nome_completo: nomeCompleto,
          data_nascimento: dataNascimento,
          plano_id: planoId,
          status: valores.status!
        })
      : this.servico.criar({
          nome_completo: nomeCompleto,
          cpf: valores.cpf!,
          data_nascimento: dataNascimento,
          plano_id: planoId
        });

    requisicao.pipe(takeUntilDestroyed()).subscribe({
      next: () => this.salvo.emit(),
      error: (resposta: HttpErrorResponse) => {
        this.erro.set(mensagemDeErro(resposta));
        this.enviando.set(false);
      }
    });
  }
}
