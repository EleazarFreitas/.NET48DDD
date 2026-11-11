using System;

namespace GestaoPedidos.Application.Abstracoes
{
    /// <summary>
    /// Log TECNICO da aplicacao (diagnostico). Nao confundir com a AUDITORIA de
    /// negocio - a diferenca esta explicada em Domain/Auditoria/RegistroDeAuditoria.cs.
    ///
    /// POR QUE UMA INTERFACE PROPRIA EM VEZ DE USAR O Serilog DIRETO?
    /// Por dois motivos praticos, nao por purismo:
    ///   1. a camada Application nao referencia pacote nenhum (veja o .csproj).
    ///      Chamar Serilog aqui obrigaria a Application a depender dele;
    ///   2. nos testes de unidade nao queremos escrever em arquivo. Injetamos um
    ///      log que nao faz nada e o teste fica limpo e rapido.
    ///
    /// A interface e minima (4 metodos) de proposito. Nao replicamos toda a API do
    /// Serilog: se ficasse igual a ela, seria mais simples usar o Serilog direto e
    /// esta interface perderia a razao de existir.
    ///
    /// === O QUE NUNCA PODE ENTRAR EM UM LOG ===
    ///   - senha, nem "so para depurar";
    ///   - token JWT completo (quem tem o log, tem a sessao);
    ///   - codigo 2FA (quem tem o log, passa pelo segundo fator);
    ///   - dado pessoal alem do necessario para diagnosticar.
    /// Log tende a ir para ferramentas de terceiros, ser lido por muita gente e
    /// ficar guardado por muito tempo. Trate o arquivo de log como publico.
    /// </summary>
    public interface ILogAplicacao
    {
        void Informacao(string mensagem, params object[] parametros);
        void Aviso(string mensagem, params object[] parametros);
        void Erro(Exception excecao, string mensagem, params object[] parametros);

        /// <summary>
        /// Eventos de seguranca (login, logout, falha de autenticacao, bloqueio).
        /// Separado do Informacao porque em producao esta trilha costuma ir para
        /// outro destino, com retencao maior, e e a primeira coisa que se olha ao
        /// investigar um incidente.
        /// </summary>
        void Seguranca(string mensagem, params object[] parametros);
    }
}
