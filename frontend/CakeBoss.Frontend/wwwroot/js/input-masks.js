// Máscaras dos campos do formulário de pedido e da aprovação no painel. Só ajudam a digitar: quem valida de verdade é o servidor,
// que aceita o telefone com ou sem formatação, o peso com vírgula ou ponto e o dinheiro como "1.234,56".
// Sem JavaScript, os campos continuam funcionando.
//   data-mask="phone": (11) 91234-5678 ou (11) 3333-4444, no máximo 11 dígitos.
//   data-mask="kg":    número com vírgula, até 2 dígitos antes (no máximo 50 kg) e 2 depois.
//   data-mask="money": estilo maquininha, os dígitos entram pelos centavos (15000 vira 150,00), no máximo 99.999.999,99.
(function () {
    'use strict';

    function formatPhone(value) {
        let digits = value.replace(/\D/g, '');

        // Colou com o código do Brasil (+55): fica só DDD e número.
        if (digits.length > 11 && digits.startsWith('55')) digits = digits.slice(2);
        digits = digits.slice(0, 11);

        if (digits.length === 0) return '';
        if (digits.length <= 2) return `(${digits}`;

        const ddd = digits.slice(0, 2);
        const number = digits.slice(2);

        if (number.length <= 4) return `(${ddd}) ${number}`;
        if (digits.length <= 10) return `(${ddd}) ${number.slice(0, 4)}-${number.slice(4)}`; // fixo: 4 + 4
        return `(${ddd}) ${number.slice(0, 5)}-${number.slice(5)}`; // celular: 5 + 4
    }

    function formatKg(value) {
        const cleaned = value.replace(/\./g, ',').replace(/[^\d,]/g, '');
        const comma = cleaned.indexOf(',');

        let whole = (comma < 0 ? cleaned : cleaned.slice(0, comma)).replace(/^0+(?=\d)/, '').slice(0, 2);
        if (comma < 0) return whole;

        const decimals = cleaned.slice(comma + 1).replace(/,/g, '').slice(0, 2);
        if (whole === '') whole = '0';
        return `${whole},${decimals}`;
    }

    function formatMoney(value) {
        // Até 10 dígitos: o maior valor que o banco guarda (99.999.999,99).
        const digits = value.replace(/\D/g, '').replace(/^0+/, '').slice(0, 10);
        if (digits === '') return '';

        const cents = digits.padStart(3, '0');
        const whole = cents.slice(0, -2).replace(/\B(?=(\d{3})+(?!\d))/g, '.');
        return `${whole},${cents.slice(-2)}`;
    }

    // Mantém o cursor depois do mesmo número de dígitos: dá para corrigir um dígito no meio sem o cursor pular para o fim.
    function keepCaret(input, formatted) {
        const caret = input.selectionStart ?? input.value.length;
        const digitsBefore = input.value.slice(0, caret).replace(/\D/g, '').length;

        input.value = formatted;

        let position = 0;
        for (let seen = 0; position < formatted.length && seen < digitsBefore; position++) {
            if (/\d/.test(formatted[position])) seen++;
        }
        input.setSelectionRange(position, position);
    }

    const formatters = { phone: formatPhone, kg: formatKg, money: formatMoney };

    document.querySelectorAll('[data-mask]').forEach(input => {
        const format = formatters[input.dataset.mask];
        if (!format) return;

        input.addEventListener('input', () => {
            const formatted = format(input.value);
            if (formatted === input.value) return;

            // Dinheiro e kg: o cursor fica sempre no fim. No dinheiro os dígitos entram pela direita (centavos), e no kg o ponto
            // vira vírgula; se o cursor voltasse para o meio, o próximo dígito entraria no lugar errado (6500 virava 500,06 e 2.5 virava 25).
            if (input.dataset.mask === 'money' || input.dataset.mask === 'kg') {
                input.value = formatted;
                input.setSelectionRange(formatted.length, formatted.length);
                return;
            }

            keepCaret(input, formatted);
        });

        // Valor que voltou do servidor (formulário com erro) também sai formatado. O dinheiro fica como veio: ele já foi
        // digitado com a máscara, e passar de novo um valor sem vírgula ("150") o leria como centavos.
        if (input.value && input.dataset.mask !== 'money') input.value = format(input.value);
    });
})();
