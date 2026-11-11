/*
    ============================================================================
    COMPORTAMENTOS COMUNS A TODAS AS TELAS
    ============================================================================

    === ORGANIZACAO DO JAVASCRIPT NESTE PROJETO ===

      Scripts/app/comum.js    -> comportamentos globais (este arquivo)
      Scripts/app/mascaras.js -> formatacao de campos (CPF, CEP, telefone)
      Scripts/app/pedidos.js  -> o que so existe na tela de pedidos

    NAO escrevemos <script> solto dentro das Views. Motivos praticos:
      - o script de uma tela nao pode ser reaproveitado por outra;
      - nao entra no bundle, entao nao e minificado nem cacheado;
      - nao da para depurar direito (o navegador mostra "pagina", nao "arquivo");
      - a tela vira uma mistura de HTML, C# e JavaScript, dificil de ler.

    === REGRA MAIS IMPORTANTE: NADA DE REGRA DE NEGOCIO AQUI ===

    JavaScript roda no computador do usuario, e portanto e TOTALMENTE
    controlavel por ele: qualquer pessoa abre o console do navegador e muda o
    que quiser. Calcular desconto, decidir se um pedido pode ser finalizado ou
    conferir permissao no JavaScript e o mesmo que nao conferir nada.

    O que o JavaScript faz aqui e apenas melhorar a EXPERIENCIA: confirmar uma
    acao, aplicar uma mascara, mostrar um "carregando". Toda decisao que importa
    acontece no servidor.

    === PADRAO data-* EM VEZ DE ONCLICK ===
    Repare que as Views nao tem onclick="...". Elas marcam o elemento com um
    atributo (data-confirmar, data-mascara) e o JavaScript encontra os elementos
    por esse atributo. Isso mantem HTML e comportamento separados e evita
    duplicar a mesma funcao inline em varios lugares.
*/

(function () {
    'use strict';

    $(function () {

        // ----------------------------------------------------------------
        // CONFIRMACAO ANTES DE ACOES DESTRUTIVAS
        //
        // Qualquer botao com data-confirmar="mensagem" pede confirmacao.
        //
        // ISTO NAO E SEGURANCA: e apenas protecao contra clique acidental.
        // Quem quiser ignorar a confirmacao envia a requisicao direto. Quem
        // protege de verdade e o [Authorize] e as regras do dominio.
        // ----------------------------------------------------------------
        $(document).on('click', '[data-confirmar]', function (evento) {
            var mensagem = $(this).data('confirmar');

            if (!window.confirm(mensagem)) {
                evento.preventDefault();
                return false;
            }

            return true;
        });

        // ----------------------------------------------------------------
        // MOSTRAR/ESCONDER UM BLOCO A PARTIR DE UM CHECKBOX
        //
        // Usado na tela de novo pedido: o endereco alternativo so aparece
        // quando o usuario desmarca "usar endereco do cliente".
        // ----------------------------------------------------------------
        $('[data-alterna]').each(function () {
            var checkbox = $(this);
            var alvo = $(checkbox.data('alterna'));

            function atualizar() {
                // O bloco aparece quando o checkbox esta DESmarcado.
                alvo.toggleClass('d-none', checkbox.is(':checked'));
            }

            checkbox.on('change', atualizar);
            atualizar(); // aplica o estado inicial ao carregar a pagina
        });

        // ----------------------------------------------------------------
        // SELECIONAR O CONTEUDO DE UM CAMPO AO CLICAR
        //
        // Usado no campo do link temporario da imagem do produto: o usuario
        // clica e o link inteiro fica selecionado, pronto para Ctrl+C.
        // E o tipo de coisa que tenta virar um onclick="this.select()" na
        // View - e e exatamente o que o padrao data-* existe para evitar.
        // ----------------------------------------------------------------
        $(document).on('click', '[data-selecionar-ao-clicar]', function () {
            this.select();
        });

        // ----------------------------------------------------------------
        // EVITAR DUPLO ENVIO DE FORMULARIO
        //
        // Sem isto, um clique duplo impaciente em "Salvar" envia DOIS POSTs e
        // cria dois registros iguais. E um problema real e frequente.
        //
        // Note que isto NAO substitui idempotencia no servidor: se a rede
        // estiver lenta e o usuario apertar F5, o navegador reenvia o POST e o
        // JavaScript nem participa. E justamente por isso todas as actions de
        // POST terminam em RedirectToAction (padrao PRG).
        // ----------------------------------------------------------------
        $('form').on('submit', function () {
            var form = $(this);

            // Formularios GET (filtros) podem ser reenviados a vontade.
            if ((form.attr('method') || 'get').toLowerCase() !== 'post') return;

            // Se a validacao do lado do cliente reprovou, nao bloqueia o botao -
            // o usuario precisa poder corrigir e enviar de novo.
            if (form.data('validator') && !form.valid()) return;

            var botoes = form.find('button[type=submit], input[type=submit]');
            botoes.prop('disabled', true).addClass('carregando');

            // Rede de seguranca: se algo impedir o envio, o botao volta a
            // funcionar em 10 segundos, em vez de ficar travado para sempre.
            setTimeout(function () {
                botoes.prop('disabled', false).removeClass('carregando');
            }, 10000);
        });
    });

    // ----------------------------------------------------------------
    // TOKEN ANTI-FORGERY EM CHAMADAS AJAX
    //
    // O filtro global exige o token em TODO POST, inclusive nos feitos por
    // AJAX. Como o jQuery nao sabe disso, adicionamos o token no cabecalho
    // de toda requisicao que altera dados.
    //
    // O token e lido do campo oculto que o Razor gera com
    // @Html.AntiForgeryToken() e reenviado no cabecalho.
    //
    // === POR QUE CABECALHO, E NAO O CAMPO DO FORMULARIO? ===
    // Porque uma chamada AJAX normalmente envia JSON, e nao um formulario
    // codificado - e nao existe campo oculto dentro de um corpo JSON.
    //
    // O SERVIDOR ENTENDE OS DOIS: Filtros/ValidarAntiForgeryEmPostAttribute.cs
    // usa o cabecalho quando ele esta presente e o campo do formulario quando
    // nao esta. E o mesmo token e a mesma validacao - muda so o transporte.
    //
    // ATENCAO: o nome do cabecalho aqui precisa bater com a constante
    // ValidarAntiForgeryEmPostAttribute.NomeDoCabecalho no servidor.
    //
    // >>> PRE-REQUISITO: a pagina precisa ter um @Html.AntiForgeryToken(). <<<
    // Sem ele nao ha de onde ler o token, o cabecalho vai vazio e o POST e
    // recusado com 500. Se uma tela so faz AJAX e nao tem formulario nenhum,
    // inclua um @Html.AntiForgeryToken() solto no Layout ou na View.
    // ----------------------------------------------------------------
    $.ajaxSetup({
        beforeSend: function (requisicao, opcoes) {
            var metodo = (opcoes.type || 'GET').toUpperCase();

            if (metodo === 'GET' || metodo === 'HEAD') return;

            var token = $('input[name="__RequestVerificationToken"]').first().val();

            if (token) {
                requisicao.setRequestHeader('RequestVerificationToken', token);
            }
        }
    });

    // Espaco de nomes da aplicacao, para os outros arquivos pendurarem funcoes
    // sem poluir o objeto global do navegador.
    window.App = window.App || {};
})();
