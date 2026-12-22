using Gaveta.Core.Arquivos;

namespace Gaveta.Core.Tests;

public sealed class ArquivosTests : IDisposable
{
    private readonly string _pasta = Directory.CreateTempSubdirectory("gaveta-arquivos-").FullName;

    public void Dispose() => Directory.Delete(_pasta, recursive: true);

    private string Criar(string relativo, int bytes = 0)
    {
        var caminho = Path.Combine(_pasta, relativo);
        Directory.CreateDirectory(Path.GetDirectoryName(caminho)!);
        File.WriteAllBytes(caminho, new byte[bytes]);
        return caminho;
    }

    [Theory]
    [InlineData(0, "0 bytes")]
    [InlineData(1, "1 byte")]
    [InlineData(1023, "1023 bytes")]
    [InlineData(1536, "1,5 KB")]
    [InlineData(49_152, "48 KB")]
    [InlineData(1_258_291, "1,2 MB")]
    [InlineData(88_080_384, "84 MB")]
    [InlineData(5_368_709_120, "5 GB")]
    public void Formata_tamanho_como_o_explorador(long bytes, string esperado)
    {
        Assert.Equal(esperado, Formatos.Tamanho(bytes));
    }

    [Fact]
    public void Formata_contagem()
    {
        Assert.Equal("1 item", Formatos.ContagemItens(1, 0, 0));
        Assert.Equal("1.234 itens · 2 selecionados (48 KB)", Formatos.ContagemItens(1234, 2, 49_152));
        Assert.Equal("6 itens · 1 selecionado", Formatos.ContagemItens(6, 1, 0));
    }

    [Theory]
    [InlineData("Relatório final.docx", null)]
    [InlineData("", "vazio")]
    [InlineData("a/b", "caracteres")]
    [InlineData("pergunta?", "caracteres")]
    [InlineData("ponto.", "terminar")]
    [InlineData("CON", "reservado")]
    [InlineData("com1.txt", "reservado")]
    [InlineData("..", "terminar")]
    public void Valida_nomes_do_windows(string nome, string? trechoDoErro)
    {
        var erro = Nomes.Validar(nome);
        if (trechoDoErro is null)
            Assert.Null(erro);
        else
            Assert.Contains(trechoDoErro, erro);
    }

    [Fact]
    public void Proximo_nome_livre()
    {
        Assert.Equal("Nova pasta", Nomes.ProximoLivre(_pasta, "Nova pasta"));
        Directory.CreateDirectory(Path.Combine(_pasta, "Nova pasta"));
        Directory.CreateDirectory(Path.Combine(_pasta, "Nova pasta (2)"));
        Assert.Equal("Nova pasta (3)", Nomes.ProximoLivre(_pasta, "Nova pasta"));

        Criar("foto.png");
        Assert.Equal("foto (2).png", Nomes.ProximoLivre(_pasta, "foto.png"));
    }

    [Fact]
    public void Detecta_pasta_dentro_de_si_mesma()
    {
        var a = Path.Combine(_pasta, "A");
        Assert.True(Nomes.EstaDentroDe(a, a));
        Assert.True(Nomes.EstaDentroDe(Path.Combine(a, "B"), a));
        Assert.False(Nomes.EstaDentroDe(Path.Combine(_pasta, "AB"), a));
    }

    [Fact]
    public void Lista_pasta_e_respeita_ocultos()
    {
        Criar("doc.txt", 10);
        Criar("sub/dentro.txt");
        Criar(".oculto");
        var oculto = Path.Combine(_pasta, ".oculto");
        File.SetAttributes(oculto, File.GetAttributes(oculto) | FileAttributes.Hidden);

        var r = Listador.Listar(_pasta, mostrarOcultos: false);
        Assert.Null(r.Erro);
        var nomes = r.Itens.Select(i => i.Nome).Order().ToList();
        // No Linux, "Hidden" vem do ponto no início do nome; no Windows, do atributo.
        Assert.Equal(["doc.txt", "sub"], nomes);
        Assert.Equal(3, Listador.Listar(_pasta, mostrarOcultos: true).Itens.Count);

        var doc = r.Itens.Single(i => i.Nome == "doc.txt");
        Assert.Equal(TipoItem.Texto, doc.Tipo);
        Assert.Equal("10 bytes", doc.TamanhoFormatado);
        Assert.True(r.Itens.Single(i => i.Nome == "sub").EhPasta);
    }

    [Fact]
    public void Pasta_inexistente_vira_erro_e_nao_lista_vazia_calada()
    {
        var r = Listador.Listar(Path.Combine(_pasta, "nao-existe"), false);
        Assert.Empty(r.Itens);
        Assert.NotNull(r.Erro);
    }

    [Fact]
    public void Ordena_pastas_primeiro_e_numeros_pelo_valor()
    {
        Criar("foto 10.png");
        Criar("foto 2.png");
        Criar("Foto 1.png");
        Directory.CreateDirectory(Path.Combine(_pasta, "zeta"));
        var itens = Listador.Listar(_pasta, true).Itens;

        Assert.Equal(["zeta", "Foto 1.png", "foto 2.png", "foto 10.png"], Listador.Ordenar(itens, Coluna.Nome, true).Select(i => i.Nome));
        // Em ordem decrescente as pastas continuam no topo.
        Assert.Equal(["zeta", "foto 10.png", "foto 2.png", "Foto 1.png"], Listador.Ordenar(itens, Coluna.Nome, false).Select(i => i.Nome));
    }

    [Fact]
    public void Ordena_por_tamanho()
    {
        Criar("grande.bin", 500);
        Criar("pequeno.bin", 5);
        Criar("medio.bin", 50);
        var nomes = Listador.Ordenar(Listador.Listar(_pasta, true).Itens, Coluna.Tamanho, true).Select(i => i.Nome);
        Assert.Equal(["pequeno.bin", "medio.bin", "grande.bin"], nomes);
    }

    [Theory]
    [InlineData("Relatório Anual 2026.pdf", "relatorio", true)]
    [InlineData("Relatório Anual 2026.pdf", "anual 2026", true)]
    [InlineData("Relatório Anual 2026.pdf", "2025", false)]
    [InlineData("qualquer", "", true)]
    public void Busca_ignora_acento_e_maiusculas(string nome, string termo, bool esperado)
    {
        Assert.Equal(esperado, Listador.Combina(nome, termo));
    }

    [Fact]
    public void Busca_em_subpastas()
    {
        Criar("a/b/c/Contrato Final.pdf");
        Criar("a/outro.txt");
        Criar("contrato-velho.doc");
        var achados = Listador.Buscar(_pasta, "contrato", false, 100, TestContext.Current.CancellationToken).Select(i => i.Nome).Order().ToList();
        Assert.Equal(["Contrato Final.pdf", "contrato-velho.doc"], achados);
        Assert.Single(Listador.Buscar(_pasta, "contrato", false, 1, TestContext.Current.CancellationToken));
    }

    [Fact]
    public void Preferencias_salvam_e_carregam()
    {
        var arquivo = Path.Combine(_pasta, "cfg", "preferencias.json");
        var p = Preferencias.Carregar(arquivo, () => [new Favorito("Downloads", "C:/Downloads")]);
        Assert.Single(p.Dados.Favoritos);

        var mudou = 0;
        p.FavoritosMudaram += (_, _) => mudou++;
        p.AdicionarFavorito(Path.Combine(_pasta, "Projetos"));
        p.AdicionarFavorito(Path.Combine(_pasta, "Projetos"));
        p.Dados.MostrarOcultos = true;
        p.Salvar();
        Assert.Equal(1, mudou);

        var de_novo = Preferencias.Carregar(arquivo, () => throw new InvalidOperationException("não devia usar os iniciais"));
        Assert.Equal(["Downloads", "Projetos"], de_novo.Dados.Favoritos.Select(f => f.Nome));
        Assert.True(de_novo.Dados.MostrarOcultos);

        de_novo.RemoverFavorito("C:/DOWNLOADS");
        Assert.Single(de_novo.Dados.Favoritos);
    }

    [Fact]
    public void Preferencias_estragadas_recomecam()
    {
        var arquivo = Criar("ruim.json");
        File.WriteAllText(arquivo, "{ isto não é json");
        var p = Preferencias.Carregar(arquivo, () => [new Favorito("Início", "/")]);
        Assert.Single(p.Dados.Favoritos);
    }
}
