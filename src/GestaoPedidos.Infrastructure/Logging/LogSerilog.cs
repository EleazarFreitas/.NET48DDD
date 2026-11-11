using System;
using System.IO;
using GestaoPedidos.Application.Abstracoes;
using Serilog;
using Serilog.Events;

namespace GestaoPedidos.Infrastructure.Logging
{
    /// <summary>
    /// Implementacao de ILogAplicacao usando Serilog.
    ///
    /// === POR QUE SERILOG E NAO Console.WriteLine / Debug.WriteLine? ===
    /// Porque Console/Debug nao existem em producao: nao ha console em um site no
    /// IIS, e Debug.WriteLine desaparece na compilacao Release. Quando o problema
    /// acontecer as 3h da manha, voce vai querer um arquivo para ler.
    ///
    /// === LOG ESTRUTURADO - A PARTE QUE MAIS IMPORTA ===
    /// Repare na diferenca entre as duas formas:
    ///
    ///   RUIM:  _log.Informacao("Cliente " + id + " criado");
    ///   BOM:   _log.Informacao("Cliente criado. Id={ClienteId}", id);
    ///
    /// Na forma ruim, cada mensagem e um texto unico e so da para procurar com
    /// Ctrl+F. Na forma boa, "ClienteId" vira um CAMPO: em ferramentas como Seq
    /// ou Elasticsearch voce consulta "ClienteId = 42" e ve tudo que aconteceu
    /// com aquele cliente. Mesmo em arquivo texto, o padrao fica consistente.
    ///
    /// Por isso a interface recebe "params object[]" e repassa para o Serilog em
    /// vez de concatenar strings antes.
    ///
    /// === NIVEIS: QUANDO USAR CADA UM ===
    ///   Informacao : fatos de negocio relevantes (pedido criado, login).
    ///   Aviso      : algo estranho, mas a aplicacao seguiu (conflito de
    ///                concorrencia, upload recusado, limite atingido).
    ///   Erro       : falhou e alguem precisa olhar. SEMPRE com a excecao junto.
    ///   Seguranca  : trilha de autenticacao (nivel Information com marcador).
    ///
    /// Nao registre Informacao dentro de laco sobre milhares de itens: log demais
    /// enche o disco e, pior, esconde as linhas que importam.
    /// </summary>
    public class LogSerilog : ILogAplicacao
    {
        private readonly ILogger _logger;

        public LogSerilog(ILogger logger)
        {
            _logger = logger;
        }

        public void Informacao(string mensagem, params object[] parametros)
        {
            _logger.Information(mensagem, parametros);
        }

        public void Aviso(string mensagem, params object[] parametros)
        {
            _logger.Warning(mensagem, parametros);
        }

        public void Erro(Exception excecao, string mensagem, params object[] parametros)
        {
            // A excecao vai como PRIMEIRO parametro do Serilog, nao concatenada na
            // mensagem. Assim o stack trace completo e preservado e as
            // InnerExceptions aparecem - que e justamente onde costuma estar a
            // causa real ("SqlException: timeout" dentro de um erro generico).
            _logger.Error(excecao, mensagem, parametros);
        }

        public void Seguranca(string mensagem, params object[] parametros)
        {
            // ForContext adiciona uma propriedade fixa. Em producao, isso permite
            // filtrar/rotear so a trilha de seguranca, que costuma ter retencao
            // maior e e a primeira coisa consultada em um incidente.
            _logger.ForContext("Categoria", "Seguranca").Information(mensagem, parametros);
        }
    }

    /// <summary>
    /// Monta o logger do Serilog na inicializacao da aplicacao.
    ///
    /// Fica na Infrastructure porque conhece detalhes de arquivo e disco; a Web
    /// so chama Criar(...) uma vez no Application_Start.
    /// </summary>
    public static class ConfiguracaoDeLog
    {
        public static ILogger Criar(string pastaDeLogs, bool ambienteDeDesenvolvimento)
        {
            if (!Directory.Exists(pastaDeLogs))
                Directory.CreateDirectory(pastaDeLogs);

            var configuracao = new LoggerConfiguration()
                .Enrich.FromLogContext()

                // Arquivo diario, mantendo 30 dias.
                //
                // Sem rotacao, um unico arquivo cresce ate encher o disco - e
                // disco cheio derruba o site inteiro, nao so o log. Sem o limite
                // de 30 dias, o mesmo acontece mais devagar. Os dois parametros
                // sao obrigatorios em qualquer configuracao seria de log.
                .WriteTo.File(
                    path: Path.Combine(pastaDeLogs, "app-.log"),
                    rollingInterval: RollingInterval.Day,
                    retainedFileCountLimit: 30,
                    outputTemplate: "{Timestamp:yyyy-MM-dd HH:mm:ss.fff zzz} [{Level:u3}] {Categoria} {Message:lj}{NewLine}{Exception}");

            // Em desenvolvimento registramos tudo em nivel Debug. (O SQL gerado
            // pelo EF NAO entra aqui: para ve-lo, ligue Database.Log
            // temporariamente - docs/docs.md, secao 24.) Em producao, Debug enche o disco e
            // deixa a aplicacao mais lenta sem trazer beneficio - e ainda aumenta
            // o risco de gravar dado sensivel sem querer.
            configuracao = ambienteDeDesenvolvimento
                ? configuracao.MinimumLevel.Debug()
                : configuracao.MinimumLevel.Information();

            return configuracao.CreateLogger();
        }
    }
}
