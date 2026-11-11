using System;
using GestaoPedidos.Domain.Comum;

namespace GestaoPedidos.Domain.Clientes
{
    /// <summary>
    /// AGGREGATE ROOT de Cliente.
    ///
    /// "Aggregate Root" quer dizer: e por aqui que se entra. Ninguem altera o
    /// endereco de um cliente por fora - chama-se cliente.AlterarEndereco(...).
    /// O agregado e a fronteira onde as regras (invariantes) sao garantidas.
    ///
    /// Repare no desenho da classe:
    ///   - todos os set sao private;
    ///   - nao existe construtor publico para uso do sistema;
    ///   - a unica forma de criar e Cliente.Criar(...);
    ///   - a unica forma de mudar e chamando um metodo com nome de negocio.
    ///
    /// Por que isso importa? Porque impede o "modelo anemico": aquela entidade que
    /// e so um saco de propriedades publicas, onde a regra acaba vazando para o
    /// Controller. Se as propriedades fossem publicas, alguem escreveria
    /// cliente.Ativo = false; dentro do Controller, e a regra de inativacao (que
    /// pode crescer: avisar por e-mail, bloquear novos pedidos...) ficaria
    /// espalhada por varios pontos do sistema.
    ///
    /// ESCOPO DO AGREGADO: Cliente NAO contem a lista de Pedidos.
    /// Poderiamos ter cliente.Pedidos, mas seria um erro de modelagem: um cliente
    /// com 10 anos de historico carregaria milhares de pedidos na memoria so para
    /// responder "este cliente esta ativo?". Agregados devem ser pequenos.
    /// Pedido e o seu proprio agregado e referencia o cliente por Id.
    /// </summary>
    public class Cliente : Entidade
    {
        public string Nome { get; private set; }
        public Email Email { get; private set; }
        public Documento Documento { get; private set; }

        /// <summary>
        /// Telefone e string simples de proposito: nao ha nenhuma regra de negocio
        /// sobre telefone neste sistema. Criar um Value Object aqui custaria uma
        /// classe + mapeamento + testes e nao protegeria nada. Simplicidade e um
        /// requisito: so abstraia quando existir um ganho concreto.
        /// </summary>
        public string Telefone { get; private set; }

        public Endereco Endereco { get; private set; }
        public bool Ativo { get; private set; }
        public DateTime DataDeCadastroUtc { get; private set; }

        // Exigido pelo EF6 para materializar a entidade vinda do banco: ele cria
        // a instancia por este construtor e depois preenche as propriedades
        // via reflexao (por isso os setters privados nao atrapalham).
        //
        // protected, e nao public, para que ninguem no codigo da aplicacao
        // consiga criar um Cliente vazio pulando a fabrica Criar(). O EF6
        // enxerga construtores nao-publicos; private tambem funcionaria, mas
        // protected e a convencao que continua valendo se um dia os proxies de
        // lazy loading forem ligados (eles herdam da entidade). Neste projeto
        // eles estao DESLIGADOS - veja BancoDeDados.cs.
        protected Cliente() { }

        /// <summary>
        /// Fabrica do agregado. Recebe os Value Objects ja construidos - isto e,
        /// ja validados. A entidade cuida do que e regra DELA (nome obrigatorio,
        /// nasce ativo, registra a data de cadastro).
        ///
        /// Por que agoraUtc vem por parametro em vez de DateTime.UtcNow aqui dentro?
        /// Para o dominio nao depender do relogio do sistema operacional, o que
        /// torna a entidade 100% testavel ("dado que hoje e 01/01/2030..."). Quem
        /// fornece a hora e a camada de aplicacao, atraves de IRelogio.
        /// </summary>
        public static Cliente Criar(string nome, Email email, Documento documento,
                                    string telefone, Endereco endereco, DateTime agoraUtc)
        {
            ValidarNome(nome);

            if (email == null) throw new ExcecaoDeDominio("E-mail e obrigatorio.");
            if (documento == null) throw new ExcecaoDeDominio("CPF/CNPJ e obrigatorio.");
            if (endereco == null) throw new ExcecaoDeDominio("Endereco e obrigatorio.");

            return new Cliente
            {
                Nome = nome.Trim(),
                Email = email,
                Documento = documento,
                Telefone = string.IsNullOrWhiteSpace(telefone) ? null : telefone.Trim(),
                Endereco = endereco,
                Ativo = true,
                DataDeCadastroUtc = agoraUtc
            };
        }

        /// <summary>
        /// Note que o Documento NAO entra aqui: CPF/CNPJ nao se "corrige" em
        /// producao sem um processo proprio (e a identidade fiscal do cliente e ja
        /// aparece em pedidos emitidos). Deixar de fora e uma decisao de negocio
        /// explicita, nao esquecimento.
        /// </summary>
        public void AlterarDadosCadastrais(string nome, Email email, string telefone)
        {
            ValidarNome(nome);
            if (email == null) throw new ExcecaoDeDominio("E-mail e obrigatorio.");

            Nome = nome.Trim();
            Email = email;
            Telefone = string.IsNullOrWhiteSpace(telefone) ? null : telefone.Trim();
        }

        public void AlterarEndereco(Endereco novoEndereco)
        {
            if (novoEndereco == null) throw new ExcecaoDeDominio("Endereco e obrigatorio.");

            // Substituicao, nao edicao: e exatamente assim que se trabalha com
            // Value Object, porque ele e imutavel.
            Endereco = novoEndereco;
        }

        public void Inativar()
        {
            // Idempotente de proposito: inativar duas vezes nao e erro do usuario,
            // e so um clique duplo. Lancar excecao aqui geraria uma tela de erro
            // para um caso que ja esta no estado desejado.
            Ativo = false;
        }

        public void Reativar()
        {
            Ativo = true;
        }

        /// <summary>
        /// Regra consultada quando um pedido e finalizado: "cliente inativo nao compra".
        ///
        /// Por que este metodo vive AQUI e nao no PedidoService?
        /// Porque a pergunta e sobre o cliente. Se amanha a regra virar
        /// "inativo OU inadimplente nao compra", so este arquivo muda.
        /// </summary>
        public bool PodeComprar()
        {
            return Ativo;
        }

        private static void ValidarNome(string nome)
        {
            ExcecaoDeDominio.Se(string.IsNullOrWhiteSpace(nome), "Nome do cliente e obrigatorio.");
            ExcecaoDeDominio.Se(nome.Trim().Length < 3, "Nome do cliente deve ter ao menos 3 caracteres.");
            ExcecaoDeDominio.Se(nome.Trim().Length > 150, "Nome do cliente nao pode ter mais de 150 caracteres.");
        }
    }
}
