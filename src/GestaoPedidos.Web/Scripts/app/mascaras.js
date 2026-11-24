/*
    ============================================================================
    MASCARAS DE CAMPOS (CPF/CNPJ, CEP, telefone)
    ============================================================================

    Aplicadas automaticamente em qualquer input com data-mascara="...".
    Veja o uso em Views/Clientes/Formulario.cshtml.

    === A MASCARA É APENAS VISUAL. NADA MAIS. ===

    Ela ajuda a digitar, e so. O valor enviado pode chegar com ou sem pontuacao,
    e isso nao é problema: o Value Object Documento remove tudo que nao for
    digito antes de validar os digitos verificadores.

    Por que insistimos nisso? Porque é comum ver sistemas que CONFIAM na
    mascara para garantir o formato. Basta desativar o JavaScript, usar o
    celular com um teclado diferente ou enviar a requisicao por outra
    ferramenta, e o dado chega em qualquer formato.

    >>> Regra: mascara é conveniencia. Validacao é no servidor. Sempre.

    === POR QUE NAO USAR UMA BIBLIOTECA DE MASCARA? ===
    Porque sao 60 linhas de codigo para tres formatos. Adicionar uma dependencia
    externa (mais um arquivo para baixar, mais uma versao para acompanhar, mais
    uma possivel falha de seguranca) por causa disso nao se paga. Se o projeto
    precisasse de 15 formatos diferentes, a conta mudaria.
*/

(function () {
    'use strict';

    function apenasDigitos(valor) {
        return (valor || '').replace(/\D/g, '');
    }

    // CPF: 000.000.000-00   |   CNPJ: 00.000.000/0000-00
    // O formato é escolhido pela QUANTIDADE de digitos, porque o mesmo campo
    // aceita pessoa fisica e juridica.
    function formatarDocumento(valor) {
        var digitos = apenasDigitos(valor).substring(0, 14);

        if (digitos.length <= 11) {
            return digitos
                .replace(/^(\d{3})(\d)/, '$1.$2')
                .replace(/^(\d{3})\.(\d{3})(\d)/, '$1.$2.$3')
                .replace(/\.(\d{3})(\d{1,2})$/, '.$1-$2');
        }

        return digitos
            .replace(/^(\d{2})(\d)/, '$1.$2')
            .replace(/^(\d{2})\.(\d{3})(\d)/, '$1.$2.$3')
            .replace(/\.(\d{3})(\d)/, '.$1/$2')
            .replace(/(\d{4})(\d{1,2})$/, '$1-$2');
    }

    // CEP: 00000-000
    function formatarCep(valor) {
        return apenasDigitos(valor)
            .substring(0, 8)
            .replace(/^(\d{5})(\d)/, '$1-$2');
    }

    // Telefone: (00) 0000-0000 ou (00) 00000-0000 (celular)
    function formatarTelefone(valor) {
        var digitos = apenasDigitos(valor).substring(0, 11);

        if (digitos.length <= 10) {
            return digitos
                .replace(/^(\d{2})(\d)/, '($1) $2')
                .replace(/(\d{4})(\d{1,4})$/, '$1-$2');
        }

        return digitos
            .replace(/^(\d{2})(\d)/, '($1) $2')
            .replace(/(\d{5})(\d{1,4})$/, '$1-$2');
    }

    var formatadores = {
        documento: formatarDocumento,
        cep: formatarCep,
        telefone: formatarTelefone
    };

    $(function () {
        // Um unico handler delegado no document, em vez de um por campo.
        // Alem de mais eficiente, funciona tambem para campos que aparecerem
        // depois (carregados por AJAX ou dentro de um modal).
        $(document).on('input', '[data-mascara]', function () {
            var campo = $(this);
            var tipo = campo.data('mascara');
            var formatador = formatadores[tipo];

            if (!formatador) return;

            campo.val(formatador(campo.val()));
        });

        // Aplica a mascara ao carregar a pagina, para os valores que ja vem
        // preenchidos do servidor (tela de edicao).
        $('[data-mascara]').each(function () {
            $(this).trigger('input');
        });
    });
})();
