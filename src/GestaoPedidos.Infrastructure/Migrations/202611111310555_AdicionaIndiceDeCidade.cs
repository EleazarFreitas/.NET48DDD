namespace GestaoPedidos.Infrastructure.Migrations
{
    using System;
    using System.Data.Entity.Migrations;

    /// <summary>
    /// Cria o indice IX_Clientes_Cidade - a segunda migration do projeto, e o
    /// exemplo real do roteiro "campo filtrado = map + migration" da secao 25
    /// de docs/docs.md.
    ///
    /// === O QUE ACONTECEU AQUI ===
    /// ClienteRepositorio.Buscar filtra por Cidade com igualdade, e o comentario
    /// la dizia "usa o indice de Cidade" - mas o indice nunca tinha sido criado.
    /// O filtro continuava correto e varria a tabela inteira. Nada quebrou,
    /// nada avisou; so a tela ficaria lenta com volume.
    ///
    /// A correcao foi em dois lugares, e PRECISA ser em dois:
    ///   1. ClienteMap.cs ganhou o HasColumnAnnotation("Index", ...) - é o que
    ///      o modelo do EF conhece;
    ///   2. esta migration leva o indice ao banco - é o que o SQL Server conhece.
    /// Mexer so no map gera o aviso "o modelo mudou" no proximo Update-Database;
    /// mexer so no banco deixa o EF sem saber que o indice existe (e a proxima
    /// migration gerada o DERRUBARIA).
    ///
    /// Este arquivo foi GERADO (ef6.exe migrations add / Add-Migration) a partir
    /// da diferenca entre o modelo atual e o snapshot guardado no .resx da
    /// migration anterior. Repare que o Up() so cria o indice: o EF comparou os
    /// dois modelos e achou exatamente uma diferenca. É assim que se confere se
    /// a migration diz o que voce queria dizer - leia o Up() antes de aplicar.
    ///
    /// FiltroPorCidadeTestes.Indice_de_cidade_existe_no_banco confere no
    /// sys.indexes que ele esta la.
    /// </summary>
    public partial class AdicionaIndiceDeCidade : DbMigration
    {
        public override void Up()
        {
            CreateIndex("dbo.Clientes", "Cidade", name: "IX_Clientes_Cidade");
        }
        
        public override void Down()
        {
            DropIndex("dbo.Clientes", "IX_Clientes_Cidade");
        }
    }
}
