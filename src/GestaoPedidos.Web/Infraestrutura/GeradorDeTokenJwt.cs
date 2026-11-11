using System;
using System.Collections.Generic;
using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using GestaoPedidos.Application.Abstracoes;
using Microsoft.IdentityModel.Tokens;

namespace GestaoPedidos.Web.Infraestrutura
{
    /// <summary>
    /// Gera os tokens JWT usados pela API.
    ///
    /// === ANATOMIA DE UM JWT ===
    /// Sao tres partes separadas por ponto:
    ///
    ///     eyJhbGciOi...  .  eyJzdWIiOiI...  .  SflKxwRJSM...
    ///     [  CABECALHO ]    [   PAYLOAD   ]    [  ASSINATURA ]
    ///        algoritmo        as claims          HMAC-SHA256
    ///
    /// >>> AS DUAS PRIMEIRAS PARTES SAO APENAS BASE64, NAO CRIPTOGRAFIA. <<<
    ///
    /// Qualquer pessoa cola o token em jwt.io e LE o conteudo. A assinatura
    /// impede ADULTERAR, nao impede LER.
    ///
    /// Consequencia pratica e absoluta:
    ///     NUNCA coloque senha, CPF, dado bancario ou qualquer segredo no payload.
    /// Coloque apenas o Id do usuario, o e-mail e as roles - o suficiente para a
    /// API saber quem esta chamando.
    /// </summary>
    public class GeradorDeTokenJwt
    {
        private readonly IConfiguracaoDaAplicacao _configuracao;

        public GeradorDeTokenJwt(IConfiguracaoDaAplicacao configuracao)
        {
            _configuracao = configuracao;
        }

        public TokenGerado Gerar(string usuarioId, string email, IEnumerable<string> roles)
        {
            var chave = new SymmetricSecurityKey(_configuracao.ChaveSecretaDeJwt);

            // HmacSha256: assinatura simetrica - a MESMA chave assina e valida.
            // Serve porque quem emite e quem valida somos nos (a mesma aplicacao).
            //
            // Se terceiros precisassem VALIDAR nossos tokens sem poder EMITI-LOS,
            // o correto seria assinatura assimetrica (RS256): eles receberiam
            // apenas a chave publica. Com HMAC, entregar a chave para validar e
            // entregar o poder de forjar tokens.
            var credenciais = new SigningCredentials(chave, SecurityAlgorithms.HmacSha256);

            var agora = DateTime.UtcNow;
            var expiraEm = agora.Add(_configuracao.DuracaoDoTokenJwt);

            var claims = new List<Claim>
            {
                // "sub" (subject): quem e o dono do token.
                new Claim(JwtRegisteredClaimNames.Sub, usuarioId),
                new Claim(ClaimTypes.NameIdentifier, usuarioId),
                new Claim(ClaimTypes.Name, email),

                // "jti": identificador unico deste token. Serve para auditoria e
                // para uma eventual lista de revogacao (veja a nota no fim).
                new Claim(JwtRegisteredClaimNames.Jti, Guid.NewGuid().ToString("N"))
            };

            // As roles viram claims. E assim que [Authorize(Roles = "Administrador")]
            // funciona nos controllers de API sem consultar o banco.
            foreach (var role in roles)
                claims.Add(new Claim(ClaimTypes.Role, role));

            var token = new JwtSecurityToken(
                issuer: _configuracao.EmissorDeJwt,
                audience: _configuracao.AudienciaDeJwt,
                claims: claims,
                notBefore: agora,
                expires: expiraEm,
                signingCredentials: credenciais);

            return new TokenGerado
            {
                Token = new JwtSecurityTokenHandler().WriteToken(token),
                ExpiraEmUtc = expiraEm,
                SegundosParaExpirar = (int)_configuracao.DuracaoDoTokenJwt.TotalSeconds
            };
        }

        // ====================================================================
        // NOTA IMPORTANTE SOBRE REVOGACAO (leia antes de usar JWT em producao)
        // ====================================================================
        //
        // Um JWT e AUTOCONTIDO: a API valida a assinatura e confia, sem consultar
        // banco nenhum. Isso e o que o torna rapido e escalavel.
        //
        // E tambem o seu maior defeito: NAO DA PARA "DESLIGAR" UM TOKEN EMITIDO.
        // Se o token vazar, ele continua valido ate expirar - nem trocar a senha
        // do usuario o invalida.
        //
        // Compare com o cookie de sessao que as telas usam: ali trocar o
        // SecurityStamp derruba as outras sessoes na proxima revalidacao - em
        // ate 30 minutos (validateInterval em Startup.Auth.cs). Nao e
        // instantaneo, mas e revogavel; o JWT nao e nem isso.
        //
        // Estrategias reais para lidar com isso:
        //   1. TOKENS CURTOS (aqui: 30 minutos). E por isso que a duracao e curta:
        //      a janela de estrago fica pequena. E a defesa mais simples e a que
        //      usamos.
        //   2. REFRESH TOKEN: o token de acesso dura minutos; um refresh token de
        //      longa duracao fica GUARDADO NO BANCO e pode ser revogado. O cliente
        //      troca o refresh por um novo acesso quando o atual expira.
        //      Nao implementamos aqui: exigiria mais uma tabela, rotacao de
        //      tokens e tratamento de reuso - complexidade que nao ensinaria nada
        //      novo sobre camadas neste projeto.
        //   3. LISTA DE REVOGACAO (blacklist) do "jti": funciona, mas destroi a
        //      principal vantagem do JWT, porque volta a exigir consulta a cada
        //      requisicao.
        //
        // Saber a limitacao do que voce escolheu faz parte de escolher bem.
    }

    public class TokenGerado
    {
        public string Token { get; set; }
        public DateTime ExpiraEmUtc { get; set; }
        public int SegundosParaExpirar { get; set; }
    }
}
