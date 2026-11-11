using System;

namespace GestaoPedidos.Domain.Comum
{
    /// <summary>
    /// Classe base de toda Entidade do domínio.
    ///
    /// O que é uma Entidade?
    /// É um objeto que tem IDENTIDADE própria. Dois clientes com o mesmo nome
    /// continuam sendo dois clientes diferentes, porque cada um tem o seu Id.
    ///
    /// Isso é o oposto de um Value Object (veja <see cref="ObjetoDeValor"/>),
    /// que é comparado pelo CONTEÚDO e não tem Id.
    ///
    /// Por que essa base existe?
    /// Só para centralizar o Id e a regra de igualdade por identidade. Nada mais.
    /// Repare que NÃO existe aqui nada de EF, de banco ou de ASP.NET: o domínio
    /// não conhece a infraestrutura que vai persisti-lo.
    /// </summary>
    public abstract class Entidade
    {
        public int Id { get; protected set; }

        /// <summary>
        /// Entidade ainda não persistida (Id == 0) é sempre considerada diferente
        /// de qualquer outra. Isso evita o bug clássico de duas entidades novas
        /// "se acharem iguais" dentro de uma lista ou HashSet.
        /// </summary>
        public bool EhTransiente()
        {
            return Id == 0;
        }

        public override bool Equals(object obj)
        {
            var outra = obj as Entidade;
            if (outra == null) return false;
            if (ReferenceEquals(this, outra)) return true;

            // Tipos diferentes nunca são iguais, mesmo com o mesmo Id.
            // Cliente #1 não é Produto #1.
            if (GetType() != outra.GetType()) return false;

            if (EhTransiente() || outra.EhTransiente()) return false;

            return Id == outra.Id;
        }

        public override int GetHashCode()
        {
            // Entidade transiente usa o hash de referência: enquanto não tem Id,
            // a única identidade confiável é a própria instância.
            return EhTransiente() ? base.GetHashCode() : Id.GetHashCode();
        }
    }
}
