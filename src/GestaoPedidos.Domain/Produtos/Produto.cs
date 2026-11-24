using GestaoPedidos.Domain.Comum;

namespace GestaoPedidos.Domain.Produtos
{
    /// <summary>
    /// Agregado Produto. Guarda o catalogo e o ESTOQUE.
    ///
    /// Ponto de modelagem importante: Produto referencia a categoria por
    /// CategoriaId (um int), e nao por um objeto Categoria.
    ///
    /// Por que? Porque Categoria é OUTRO agregado. A regra "um agregado referencia
    /// outro agregado por Id" evita dois problemas classicos:
    ///   1. carregar meio banco na memoria em cascata;
    ///   2. alguem alterar a categoria por dentro do produto
    ///      (produto.Categoria.Nome = "x") e furar as regras da Categoria.
    ///
    /// Para EXIBIR o nome da categoria na tela, a camada de leitura faz um join /
    /// Include. Isso é consulta, nao alteracao - e consulta pode juntar o que quiser.
    /// </summary>
    public class Produto : Entidade
    {
        public string Nome { get; private set; }

        /// <summary>Codigo interno do produto. Unico - garantido tambem por indice no banco.</summary>
        public string Sku { get; private set; }

        public string Descricao { get; private set; }
        public Dinheiro Preco { get; private set; }
        public int CategoriaId { get; private set; }
        public int QuantidadeEmEstoque { get; private set; }
        public bool Ativo { get; private set; }

        /// <summary>
        /// Guardamos apenas o NOME do arquivo, nunca o caminho completo em disco.
        ///
        /// Motivos:
        ///   - seguranca: caminho vindo do banco para o disco é um vetor classico
        ///     de path traversal (..\..\web.config);
        ///   - portabilidade: mudar a pasta de upload (ou ir para um storage em
        ///     nuvem) nao exige reescrever linha nenhuma do banco.
        /// Quem sabe transformar nome em caminho é o IArmazenamentoDeArquivos.
        /// </summary>
        public string NomeDoArquivoDeImagem { get; private set; }

        /// <summary>
        /// Controle de concorrencia otimista (coluna rowversion no SQL Server).
        /// O estoque é o dado mais disputado do sistema: dois pedidos simultaneos
        /// podem brigar pelo ultimo item. Veja o comentario em BaixarEstoque() e
        /// o mapeamento em Infrastructure/Dados/Mapeamentos/ProdutoMap.cs.
        /// </summary>
        public byte[] RowVersion { get; private set; }

        protected Produto() { }

        public static Produto Criar(string nome, string sku, string descricao,
                                    Dinheiro preco, int categoriaId, int quantidadeInicial)
        {
            ValidarNome(nome);
            ValidarSku(sku);
            ValidarPreco(preco);

            ExcecaoDeDominio.Se(categoriaId <= 0, "Produto deve pertencer a uma categoria.");
            ExcecaoDeDominio.Se(quantidadeInicial < 0, "Quantidade inicial nao pode ser negativa.");

            return new Produto
            {
                Nome = nome.Trim(),
                Sku = sku.Trim().ToUpperInvariant(),
                Descricao = string.IsNullOrWhiteSpace(descricao) ? null : descricao.Trim(),
                Preco = preco,
                CategoriaId = categoriaId,
                QuantidadeEmEstoque = quantidadeInicial,
                Ativo = true
            };
        }

        public void AlterarDados(string nome, string sku, string descricao, Dinheiro preco, int categoriaId)
        {
            ValidarNome(nome);
            ValidarSku(sku);
            ValidarPreco(preco);
            ExcecaoDeDominio.Se(categoriaId <= 0, "Produto deve pertencer a uma categoria.");

            Nome = nome.Trim();
            Sku = sku.Trim().ToUpperInvariant();
            Descricao = string.IsNullOrWhiteSpace(descricao) ? null : descricao.Trim();
            Preco = preco;
            CategoriaId = categoriaId;
        }

        public void DefinirImagem(string nomeDoArquivo)
        {
            NomeDoArquivoDeImagem = string.IsNullOrWhiteSpace(nomeDoArquivo) ? null : nomeDoArquivo;
        }

        /// <summary>
        /// INVARIANTE CENTRAL DESTE AGREGADO: o estoque nunca fica negativo.
        ///
        /// Repare que a regra esta aqui dentro e nao no PedidoService. Se estivesse
        /// no service, qualquer novo caminho que desse baixa em estoque (uma API,
        /// uma importacao, um job noturno) precisaria lembrar de repetir a
        /// verificacao - e um dia alguem esqueceria. Estando na entidade, é
        /// impossivel furar: nao existe outro caminho para mexer no estoque.
        ///
        /// ATENCAO (concorrencia): esta verificacao protege contra o estoque ficar
        /// negativo DENTRO desta instancia em memoria. Dois pedidos simultaneos
        /// para o ultimo item ainda poderiam passar os dois aqui. Por isso o
        /// Produto tem uma coluna RowVersion e o EF6 detecta a colisao no
        /// SaveChanges (DbUpdateConcurrencyException).
        /// Veja Infrastructure/Dados/Mapeamentos/ProdutoMap.cs e
        /// Application/Pedidos/PedidoAppServico.cs (metodo Finalizar).
        /// </summary>
        public void BaixarEstoque(int quantidade)
        {
            ExcecaoDeDominio.Se(quantidade <= 0, "Quantidade para baixa deve ser maior que zero.");

            ExcecaoDeDominio.Se(quantidade > QuantidadeEmEstoque,
                string.Format("Estoque insuficiente para o produto {0}. Disponivel: {1}, solicitado: {2}.",
                    Nome, QuantidadeEmEstoque, quantidade));

            QuantidadeEmEstoque -= quantidade;
        }

        /// <summary>Usada quando um pedido é cancelado: devolve os itens ao estoque.</summary>
        public void ReporEstoque(int quantidade)
        {
            ExcecaoDeDominio.Se(quantidade <= 0, "Quantidade para reposicao deve ser maior que zero.");
            QuantidadeEmEstoque += quantidade;
        }

        /// <summary>
        /// INVENTARIO: define a quantidade em estoque para um valor absoluto.
        ///
        /// === POR QUE UM METODO SEPARADO, E NAO UM PARAMETRO DE AlterarDados? ===
        ///
        /// Porque sao operacoes de NEGOCIO diferentes, com rastros diferentes:
        ///
        ///   AlterarDados   -> "o cadastro do produto mudou" (nome, preco, categoria)
        ///   AjustarEstoque -> "a contagem fisica mudou"     (entrou mercadoria,
        ///                      houve perda, o inventario corrigiu a diferenca)
        ///
        /// Quem audita um sistema de vendas quase nunca quer saber que o nome do
        /// produto mudou; quer saber quem mexeu no estoque e por que. Com um
        /// metodo proprio, o caso de uso consegue gravar uma linha de auditoria
        /// especifica (veja ProdutoAppServico.Atualizar) em vez de esconder uma
        /// mudanca de estoque dentro de um generico "produto alterado".
        ///
        /// >>> ESTE METODO NASCEU DE UM BUG REAL DESTE PROJETO. <<<
        /// A tela de edicao mostrava um campo "Quantidade em estoque", o usuario
        /// digitava um valor novo, a tela dizia "Produto atualizado com sucesso"
        /// e o estoque NAO mudava: AlterarDados simplesmente nao recebia esse
        /// dado. Nada falhava, nada aparecia no log - a pior especie de bug.
        /// Havia duas correcoes possiveis: tirar o campo da tela, ou fazer o
        /// campo funcionar. Como um sistema de vendas sem ajuste de estoque nao
        /// se sustenta (so seria possivel dar baixa vendendo), a escolha foi
        /// fazer funcionar - e dar a operacao o nome que o negocio usa.
        /// </summary>
        public void AjustarEstoque(int novaQuantidade)
        {
            ExcecaoDeDominio.Se(novaQuantidade < 0, "Quantidade em estoque nao pode ser negativa.");

            QuantidadeEmEstoque = novaQuantidade;
        }

        public bool TemEstoqueDisponivel(int quantidade)
        {
            return Ativo && QuantidadeEmEstoque >= quantidade;
        }

        /// <summary>
        /// O produto pode ser OFERECIDO em um pedido novo?
        ///
        /// === POR QUE ISSO É UMA PERGUNTA DE DOMINIO, E NAO DE TELA? ===
        ///
        /// A tela de detalhe do pedido monta um combo "adicionar item". Antes,
        /// esse combo listava todos os produtos ATIVOS - inclusive os zerados.
        /// O usuario adicionava, montava o pedido inteiro e so descobria o
        /// problema ao clicar em "Finalizar", quando ReservaDeEstoque recusava.
        ///
        /// A correcao poderia ter sido feita na View ("esconda os com estoque 0").
        /// Nao foi, e a razao importa: "o que pode ser vendido" é uma REGRA, e
        /// regra escrita na tela vale so naquela tela. A API, uma importacao ou
        /// uma tela futura repetiriam o filtro - ou esqueceriam dele.
        ///
        /// Estando aqui, a regra tem um nome, um lugar e um teste. A tela apenas
        /// PERGUNTA. E repare que isto nao substitui a verificacao de
        /// ReservaDeEstoque na finalizacao: esta aqui evita oferecer o que nao da
        /// para vender; a de la garante que nao se venda o que nao existe, mesmo
        /// que o estoque acabe entre montar o pedido e finaliza-lo.
        /// </summary>
        public bool DisponivelParaVenda()
        {
            return Ativo && QuantidadeEmEstoque > 0;
        }

        public void Inativar() { Ativo = false; }

        public void Reativar() { Ativo = true; }

        private static void ValidarNome(string nome)
        {
            ExcecaoDeDominio.Se(string.IsNullOrWhiteSpace(nome), "Nome do produto e obrigatorio.");
            ExcecaoDeDominio.Se(nome.Trim().Length > 150, "Nome do produto nao pode ter mais de 150 caracteres.");
        }

        private static void ValidarSku(string sku)
        {
            ExcecaoDeDominio.Se(string.IsNullOrWhiteSpace(sku), "SKU e obrigatorio.");
            ExcecaoDeDominio.Se(sku.Trim().Length > 30, "SKU nao pode ter mais de 30 caracteres.");
        }

        private static void ValidarPreco(Dinheiro preco)
        {
            if (preco == null) throw new ExcecaoDeDominio("Preco e obrigatorio.");

            // Dinheiro ja garante "nao negativo". Aqui a regra é mais forte e é de
            // NEGOCIO: nao vendemos produto a custo zero neste sistema.
            ExcecaoDeDominio.Se(preco.EhZero(), "Preco do produto deve ser maior que zero.");
        }
    }
}
