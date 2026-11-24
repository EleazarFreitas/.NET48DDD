using System;
using System.Collections.Generic;
using System.Data.Entity;
using System.Linq;
using GestaoPedidos.Domain.Auditoria;
using GestaoPedidos.Domain.Comum;
using GestaoPedidos.Domain.Seguranca;

namespace GestaoPedidos.Infrastructure.Dados.Repositorios
{
    public class AuditoriaRepositorio : IAuditoriaRepositorio
    {
        private readonly BancoDeDados _contexto;

        public AuditoriaRepositorio(BancoDeDados contexto)
        {
            _contexto = contexto;
        }

        public void Adicionar(RegistroDeAuditoria registro)
        {
            _contexto.RegistrosDeAuditoria.Add(registro);
        }

        public ResultadoPaginado<RegistroDeAuditoria> Buscar(string termoDeBusca, string entidade,
                                                             DateTime? dataInicial, DateTime? dataFinal,
                                                             Paginacao paginacao)
        {
            IQueryable<RegistroDeAuditoria> consulta = _contexto.RegistrosDeAuditoria.AsNoTracking();

            if (!string.IsNullOrWhiteSpace(termoDeBusca))
            {
                var termo = termoDeBusca.Trim();
                consulta = consulta.Where(r =>
                    r.UsuarioEmail.Contains(termo) ||
                    r.Detalhes.Contains(termo) ||
                    r.EntidadeId.Contains(termo));
            }

            if (!string.IsNullOrWhiteSpace(entidade))
                consulta = consulta.Where(r => r.Entidade == entidade);

            if (dataInicial.HasValue)
                consulta = consulta.Where(r => r.DataUtc >= dataInicial.Value);

            if (dataFinal.HasValue)
            {
                var limite = dataFinal.Value.Date.AddDays(1);
                consulta = consulta.Where(r => r.DataUtc < limite);
            }

            var total = consulta.Count();

            var itens = consulta
                .OrderByDescending(r => r.DataUtc)
                .ThenByDescending(r => r.Id)
                .Skip(paginacao.QuantidadeAPular)
                .Take(paginacao.Tamanho)
                .ToList();

            return new ResultadoPaginado<RegistroDeAuditoria>(itens, total, paginacao.Pagina, paginacao.Tamanho);
        }
    }

    public class CodigoDeVerificacaoRepositorio : ICodigoDeVerificacaoRepositorio
    {
        private readonly BancoDeDados _contexto;

        public CodigoDeVerificacaoRepositorio(BancoDeDados contexto)
        {
            _contexto = contexto;
        }

        public void Adicionar(CodigoDeVerificacao codigo)
        {
            _contexto.CodigosDeVerificacao.Add(codigo);
        }

        /// <summary>
        /// Sem AsNoTracking de proposito: estes objetos VAO ser alterados
        /// (a validacao incrementa o contador de tentativas e marca o codigo como
        /// usado). Com AsNoTracking, o EF nao geraria UPDATE nenhum e o limite de
        /// tentativas simplesmente nao funcionaria - a protecao contra forca bruta
        /// viraria decoracao, sem nenhum erro visivel.
        /// </summary>
        public IReadOnlyList<CodigoDeVerificacao> ObterNaoUtilizados(string usuarioId, PropositoDoCodigo proposito)
        {
            return _contexto.CodigosDeVerificacao
                .Where(c => c.UsuarioId == usuarioId
                         && c.Proposito == proposito
                         && c.UtilizadoEmUtc == null)
                .OrderByDescending(c => c.CriadoEmUtc)
                .ToList();
        }

        public int ContarGeradosRecentemente(string usuarioId, PropositoDoCodigo proposito, int minutos)
        {
            // DateTime.UtcNow aparece aqui - e so aqui - de proposito.
            //
            // Nas camadas Domain e Application usamos IRelogio para poder controlar
            // o tempo nos testes. Este metodo, porem, é uma CONSULTA: o valor
            // precisa ser traduzido para o SQL, e so um teste de integracao (com
            // banco real) o exercitaria - e hoje esse teste NAO existe (veja a
            // lista de buracos em docs/docs.md, secao 23). A regra de limite que
            // depende deste numero é testada na Application, contra o duble.
            // Injetar o relogio aqui nao traria ganho de testabilidade.
            var limite = DateTime.UtcNow.AddMinutes(-minutos);

            return _contexto.CodigosDeVerificacao
                .Count(c => c.UsuarioId == usuarioId
                         && c.Proposito == proposito
                         && c.CriadoEmUtc >= limite);
        }
    }
}
