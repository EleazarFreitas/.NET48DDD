using System.Collections.Generic;
using System.Linq;

namespace GestaoPedidos.Domain.Comum
{
    /// <summary>
    /// Classe base de Value Object (Objeto de Valor).
    ///
    /// O que é?
    /// Um objeto sem identidade, comparado pelo seu conteúdo e IMUTÁVEL.
    /// Exemplo: um endereço. Se você trocar a rua, é outro endereço — você não
    /// "altera" um endereço, você substitui por outro.
    ///
    /// Por que usar?
    /// 1. Ele carrega a validação junto. Um <see cref="Clientes.Email"/> só existe
    ///    se for válido — não dá para "esquecer de validar" depois.
    /// 2. Elimina a "obsessão por tipos primitivos": em vez de passear com
    ///    `string email` por todas as camadas, você passeia com um Email.
    ///
    /// QUANDO **NÃO** USAR:
    /// Não crie Value Object para tudo. Em `Cliente.Telefone` usamos uma string
    /// simples, porque não há regra de negócio real sobre telefone neste sistema:
    /// criar um VO ali adicionaria uma classe, um mapeamento no EF e um teste,
    /// sem nenhum benefício. Complexidade só se paga com benefício.
    /// </summary>
    public abstract class ObjetoDeValor
    {
        /// <summary>
        /// Cada Value Object declara quais campos formam a sua identidade.
        /// A comparação e o hash são derivados daqui — assim não precisamos
        /// reescrever Equals/GetHashCode em cada VO (e errar em algum).
        /// </summary>
        protected abstract IEnumerable<object> ObterComponentesDeIgualdade();

        public override bool Equals(object obj)
        {
            if (obj == null || obj.GetType() != GetType()) return false;

            var outro = (ObjetoDeValor)obj;
            return ObterComponentesDeIgualdade()
                .SequenceEqual(outro.ObterComponentesDeIgualdade());
        }

        public override int GetHashCode()
        {
            unchecked
            {
                return ObterComponentesDeIgualdade()
                    .Aggregate(17, (hash, componente) =>
                        hash * 23 + (componente == null ? 0 : componente.GetHashCode()));
            }
        }

        public static bool operator ==(ObjetoDeValor a, ObjetoDeValor b)
        {
            if (ReferenceEquals(a, null) && ReferenceEquals(b, null)) return true;
            if (ReferenceEquals(a, null) || ReferenceEquals(b, null)) return false;
            return a.Equals(b);
        }

        public static bool operator !=(ObjetoDeValor a, ObjetoDeValor b)
        {
            return !(a == b);
        }
    }
}
