using GestaoPedidos.Domain.Comum;

namespace GestaoPedidos.Domain.Produtos
{
    /// <summary>
    /// Agregado Categoria - deliberadamente SIMPLES.
    ///
    /// Este arquivo existe tambem como licao: nem todo agregado precisa ser rico.
    /// Categoria tem praticamente so nome e status. Nao inventamos Value Objects,
    /// eventos de dominio ou servicos para ela - isso seria cerimonia sem valor.
    ///
    /// Mesmo assim ela NAO é uma classe de propriedades publicas soltas: o nome
    /// continua sendo validado em um unico lugar. O padrao (construtor privado +
    /// metodo de fabrica + metodos de negocio) é mantido por consistencia, para
    /// que qualquer entidade do sistema seja lida da mesma forma.
    ///
    /// Este é o agregado mais simples do sistema, e por isso o modelo recomendado
    /// para copiar ao criar uma entidade nova (docs/docs.md, secoes 10 e 25).
    /// </summary>
    public class Categoria : Entidade
    {
        public string Nome { get; private set; }
        public string Descricao { get; private set; }
        public bool Ativa { get; private set; }

        protected Categoria() { }

        public static Categoria Criar(string nome, string descricao)
        {
            ValidarNome(nome);

            return new Categoria
            {
                Nome = nome.Trim(),
                Descricao = string.IsNullOrWhiteSpace(descricao) ? null : descricao.Trim(),
                Ativa = true
            };
        }

        public void Alterar(string nome, string descricao)
        {
            ValidarNome(nome);

            Nome = nome.Trim();
            Descricao = string.IsNullOrWhiteSpace(descricao) ? null : descricao.Trim();
        }

        public void Inativar() { Ativa = false; }

        public void Reativar() { Ativa = true; }

        private static void ValidarNome(string nome)
        {
            ExcecaoDeDominio.Se(string.IsNullOrWhiteSpace(nome), "Nome da categoria e obrigatorio.");
            ExcecaoDeDominio.Se(nome.Trim().Length > 80, "Nome da categoria nao pode ter mais de 80 caracteres.");
        }
    }
}
