/*
    ============================================================================
    AUTOCOMPLETE DE CLIENTES - exemplo de AJAX neste projeto
    ============================================================================

    Este arquivo existe para demonstrar o fluxo AJAX completo:

        digitacao no campo
           v
        aguarda 300ms (debounce)
           v
        GET /Clientes/Buscar?termo=...
           v
        ClientesController.Buscar -> IClienteAppServico -> repositorio -> SQL
           v
        JSON de volta
           v
        lista de sugestoes na tela

    Note que o endpoint chamado é o MESMO Application Service usado pelas telas.
    Nao existe uma "consulta paralela" so para o AJAX - seria mais um lugar para
    a regra divergir.

    === O QUE ESTE ARQUIVO NAO FAZ ===
    Nao valida nada, nao calcula nada, nao decide nada. Ele so pede dados e
    desenha o resultado. Toda decisao esta no servidor.

    === ONDE ELE É USADO ===
    Em Views/Pedidos/Novo.cshtml, no campo de escolha do cliente. Ele substituiu
    um <select> que carregava no maximo 100 clientes - com 101 cadastrados, o
    centesimo primeiro sumia da tela sem nenhum aviso.

    === COMO ATIVAR EM OUTRA TELA ===
    Basta um input com estes atributos:

        data-autocomplete-cliente          liga o componente
        data-url="/Clientes/Buscar"        de onde vem o JSON (use Url.Action)
        data-campo-id="ClienteId"          nome do campo escondido que recebe o Id

    E carregar o bundle na tela:  @Scripts.Render("~/bundles/pedidos")
*/

(function () {
    'use strict';

    var ATRASO_EM_MS = 300;
    var MINIMO_DE_CARACTERES = 2;

    function iniciar(campo) {
        var entrada = $(campo);
        var temporizador = null;

        var caixa = $('<div class="sugestoes d-none"></div>');
        entrada.parent().css('position', 'relative').append(caixa);

        // Campo escondido que guarda o Id escolhido. O usuario ve o NOME; o
        // formulario envia o ID. Enviar o nome digitado obrigaria o servidor a
        // adivinhar de quem se trata - e dois clientes podem ter o mesmo nome.
        var campoDeId = $('<input type="hidden">').attr('name', entrada.data('campo-id') || 'clienteId');
        entrada.after(campoDeId);

        entrada.on('input', function () {
            var termo = entrada.val().trim();

            // Qualquer digitacao invalida a selecao anterior. Sem isto, o
            // usuario escolheria o cliente A, editaria o texto e o formulario
            // continuaria enviando o Id de A - um bug silencioso e dificil de
            // reproduzir.
            campoDeId.val('');

            // DEBOUNCE: espera o usuario parar de digitar.
            //
            // Sem isto, "padaria" (7 letras) dispararia 7 consultas ao banco,
            // e as respostas poderiam chegar fora de ordem, fazendo a lista
            // "piscar" com resultados de buscas antigas.
            clearTimeout(temporizador);

            if (termo.length < MINIMO_DE_CARACTERES) {
                caixa.addClass('d-none').empty();
                return;
            }

            temporizador = setTimeout(function () { buscar(termo); }, ATRASO_EM_MS);
        });

        function buscar(termo) {
            entrada.addClass('carregando');

            $.getJSON(entrada.data('url'), { termo: termo })
                .done(function (itens) {
                    desenhar(itens);
                })
                .fail(function (resposta) {
                    // Falha de AJAX NAO pode ser engolida em silencio: o usuario
                    // ficaria olhando um campo que "nao faz nada" sem entender.
                    caixa.removeClass('d-none').html(
                        '<div class="item text-danger">Nao foi possivel buscar clientes agora.</div>');

                    // O console ajuda a diagnosticar. Repare que registramos o
                    // STATUS, e nao o corpo inteiro da resposta - ela pode conter
                    // dados que nao devem ficar visiveis no console do navegador.
                    if (window.console) {
                        console.warn('Falha na busca de clientes. Status:', resposta.status);
                    }
                })
                .always(function () {
                    entrada.removeClass('carregando');
                });
        }

        function desenhar(itens) {
            caixa.empty();

            if (!itens || itens.length === 0) {
                caixa.removeClass('d-none')
                     .html('<div class="item text-muted">Nenhum cliente encontrado.</div>');
                return;
            }

            $.each(itens, function (indice, item) {
                // .text() em vez de .html(): o nome do cliente vem do banco, ou
                // seja, foi digitado por alguem. Inserindo como HTML, um nome
                // como <img src=x onerror=alert(1)> executaria script na tela.
                //
                // Isso é XSS, e o Razor protege automaticamente nas Views - mas
                // no JavaScript a responsabilidade é sua. .text() escapa; .html() nao.
                var linha = $('<div class="item"></div>')
                    .text(item.texto + ' - ' + item.documento)
                    .on('click', function () {
                        entrada.val(item.texto);
                        campoDeId.val(item.id);
                        caixa.addClass('d-none').empty();
                    });

                caixa.append(linha);
            });

            caixa.removeClass('d-none');
        }

        // Fecha a lista ao clicar fora.
        $(document).on('click', function (evento) {
            if (!$(evento.target).closest(entrada.parent()).length) {
                caixa.addClass('d-none');
            }
        });
    }

    $(function () {
        $('[data-autocomplete-cliente]').each(function () {
            iniciar(this);
        });
    });
})();
