using System;

namespace GestaoPedidos.Application.Abstracoes
{
    /// <summary>
    /// Fornece a hora atual.
    ///
    /// "SERIO, UMA INTERFACE PARA DateTime.UtcNow?"
    /// Sim, e este é um dos poucos casos em que a abstracao se paga sozinha.
    ///
    /// O problema: DateTime.UtcNow é uma dependencia ESCONDIDA e INCONTROLAVEL.
    /// Tente testar a regra "o codigo 2FA expira em 5 minutos" com ele: o teste
    /// teria que dormir 5 minutos de verdade. Ninguem faz isso, entao a regra
    /// simplesmente nao seria testada - que é o que acontece na maioria dos
    /// projetos.
    ///
    /// Com esta interface, o teste avanca o relogio instantaneamente:
    ///
    ///     var relogio = new RelogioFalso(new DateTime(2026, 1, 1, 10, 0, 0));
    ///     servico.GerarEEnviar(...);
    ///     relogio.Avancar(TimeSpan.FromMinutes(6));
    ///     // agora o codigo deve estar expirado
    ///
    /// (Esquema simplificado; o teste real esta em
    /// tests/GestaoPedidos.UnitTests/Dominio/CodigoDeVerificacaoTestes.cs.)
    ///
    /// O RelogioFalso e os demais dubles ficam todos em um unico arquivo:
    /// tests/GestaoPedidos.UnitTests/Dubles/Dubles.cs.
    ///
    /// POR QUE UTC E NAO DateTime.Now?
    /// Porque horario local muda (horario de verao, servidor em outro fuso) e
    /// nesses momentos existem instantes ambiguos ou inexistentes. Regra pratica:
    /// GRAVE SEMPRE EM UTC, converta para o fuso do usuario apenas na hora de
    /// EXIBIR. Todas as propriedades de data do dominio terminam em "Utc" para
    /// tornar essa decisao visivel no proprio nome.
    /// </summary>
    public interface IRelogio
    {
        DateTime AgoraUtc { get; }
    }
}
