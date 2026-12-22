using System.Diagnostics;
using System.Runtime.InteropServices;

namespace Gaveta.App.Servicos;

/// <summary>
/// Operações de arquivo feitas pelo próprio Windows (SHFileOperation): mesma janela de progresso,
/// mesma pergunta de "substituir ou ignorar" e mesmo Desfazer (Ctrl+Z) do Explorador.
/// </summary>
public static class Shell
{
    private const uint FO_MOVE = 1, FO_COPY = 2, FO_DELETE = 3, FO_RENAME = 4;
    private const ushort FOF_RENAMEONCOLLISION = 0x0008;
    private const ushort FOF_NOCONFIRMATION = 0x0010;
    private const ushort FOF_ALLOWUNDO = 0x0040;
    private const ushort FOF_NOCONFIRMMKDIR = 0x0200;
    private const ushort FOF_WANTNUKEWARNING = 0x4000;

    public sealed record Resultado(bool Ok, bool Cancelado, string? Erro);

    public static Task<Resultado> ParaLixeiraAsync(nint janela, IReadOnlyCollection<string> caminhos) =>
        RodarAsync(janela, FO_DELETE, caminhos, null, FOF_ALLOWUNDO | FOF_NOCONFIRMATION | FOF_WANTNUKEWARNING);

    public static Task<Resultado> CopiarAsync(nint janela, IReadOnlyCollection<string> caminhos, string destino)
    {
        // Colar na mesma pasta de origem cria "arquivo - Cópia" em vez de perguntar se substitui.
        var mesmaPasta = caminhos.All(c => MesmaPasta(Path.GetDirectoryName(c), destino));
        var flags = (ushort)(FOF_ALLOWUNDO | FOF_NOCONFIRMMKDIR | (mesmaPasta ? FOF_RENAMEONCOLLISION : 0));
        return RodarAsync(janela, FO_COPY, caminhos, destino, flags);
    }

    public static Task<Resultado> MoverAsync(nint janela, IReadOnlyCollection<string> caminhos, string destino)
    {
        var aMover = caminhos.Where(c => !MesmaPasta(Path.GetDirectoryName(c), destino)).ToList();
        if (aMover.Count == 0)
            return Task.FromResult(new Resultado(true, false, null));
        return RodarAsync(janela, FO_MOVE, aMover, destino, (ushort)(FOF_ALLOWUNDO | FOF_NOCONFIRMMKDIR));
    }

    public static Task<Resultado> RenomearAsync(nint janela, string caminho, string novoNome) =>
        RodarAsync(janela, FO_RENAME, [caminho], Path.Combine(Path.GetDirectoryName(caminho)!, novoNome), FOF_ALLOWUNDO);

    public static bool MesmaUnidade(string a, string b) =>
        string.Equals(Path.GetPathRoot(a), Path.GetPathRoot(b), StringComparison.OrdinalIgnoreCase);

    private static bool MesmaPasta(string? a, string b) =>
        a is not null && string.Equals(Path.TrimEndingDirectorySeparator(a), Path.TrimEndingDirectorySeparator(b), StringComparison.OrdinalIgnoreCase);

    /// <summary>Abre o arquivo no programa padrão.</summary>
    public static string? Abrir(string caminho) => Executar(caminho, null);

    public static string? AbrirCom(nint janela, string caminho) => Executar(caminho, "openas", janela);

    public static string? Propriedades(nint janela, string caminho) => Executar(caminho, "properties", janela);

    public static string? MostrarNoExplorador(string caminho)
    {
        try
        {
            var argumento = File.Exists(caminho) ? $"/select,\"{caminho}\"" : $"\"{caminho}\"";
            Process.Start(new ProcessStartInfo("explorer.exe", argumento) { UseShellExecute = true });
            return null;
        }
        catch (Exception e)
        {
            return "Não foi possível abrir o Explorador: " + e.Message;
        }
    }

    private static string? Executar(string caminho, string? verbo, nint janela = 0)
    {
        var info = new SHELLEXECUTEINFO
        {
            cbSize = Marshal.SizeOf<SHELLEXECUTEINFO>(),
            fMask = SEE_MASK_INVOKEIDLIST | SEE_MASK_FLAG_NO_UI,
            hwnd = janela,
            lpVerb = verbo,
            lpFile = caminho,
            lpDirectory = Path.GetDirectoryName(caminho),
            nShow = 1, // SW_SHOWNORMAL
        };
        if (ShellExecuteExW(ref info))
            return null;
        var codigo = Marshal.GetLastWin32Error();
        return codigo switch
        {
            1155 => "Nenhum programa está associado a esse tipo de arquivo. Use \"Abrir com\".", // ERROR_NO_ASSOCIATION
            1223 => null, // o usuário cancelou
            _ => $"Não foi possível abrir \"{Path.GetFileName(caminho)}\" (erro {codigo}).",
        };
    }

    private static Task<Resultado> RodarAsync(nint janela, uint funcao, IReadOnlyCollection<string> origem, string? destino, ushort flags)
    {
        var conclusao = new TaskCompletionSource<Resultado>();
        // SHFileOperation mostra janelas próprias; roda numa thread STA separada para não travar a interface.
        var thread = new Thread(() =>
        {
            try
            {
                var op = new SHFILEOPSTRUCT
                {
                    hwnd = janela,
                    wFunc = funcao,
                    pFrom = string.Join('\0', origem) + '\0', // lista terminada em dois nulos
                    pTo = destino is null ? null : destino + '\0',
                    fFlags = flags,
                };
                var codigo = SHFileOperationW(ref op);
                if (op.fAnyOperationsAborted)
                    conclusao.SetResult(new Resultado(false, true, null));
                else if (codigo != 0)
                    conclusao.SetResult(new Resultado(false, false, MensagemErro(codigo)));
                else
                    conclusao.SetResult(new Resultado(true, false, null));
            }
            catch (Exception e)
            {
                conclusao.SetResult(new Resultado(false, false, e.Message));
            }
        });
        thread.SetApartmentState(ApartmentState.STA);
        thread.IsBackground = true;
        thread.Start();
        return conclusao.Task;
    }

    private static string MensagemErro(int codigo) => codigo switch
    {
        0x71 => "Origem e destino são o mesmo arquivo.",
        0x72 => "Não dá pra mover ou copiar uma pasta para dentro dela mesma.",
        0x75 => "A operação foi cancelada.",
        0x78 => "Acesso negado. Talvez o arquivo esteja aberto em outro programa ou você não tenha permissão.",
        0x79 => "O caminho ficou longo demais.",
        0x7A => "O caminho de destino é longo demais.",
        0x7C => "O caminho é inválido.",
        0x10000 => "Erro no destino.",
        2 => "Arquivo não encontrado. Ele pode ter sido movido ou excluído.",
        5 => "Acesso negado. Talvez o arquivo esteja aberto em outro programa ou você não tenha permissão.",
        32 => "O arquivo está sendo usado por outro programa.",
        112 => "Não há espaço suficiente no disco.",
        _ => $"A operação falhou (código {codigo}).",
    };

    private const uint SEE_MASK_INVOKEIDLIST = 0x0000000C;
    private const uint SEE_MASK_FLAG_NO_UI = 0x00000400;

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    private struct SHFILEOPSTRUCT
    {
        public nint hwnd;
        public uint wFunc;
        [MarshalAs(UnmanagedType.LPWStr)] public string pFrom;
        [MarshalAs(UnmanagedType.LPWStr)] public string? pTo;
        public ushort fFlags;
        [MarshalAs(UnmanagedType.Bool)] public bool fAnyOperationsAborted;
        public nint hNameMappings;
        [MarshalAs(UnmanagedType.LPWStr)] public string? lpszProgressTitle;
    }

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    private struct SHELLEXECUTEINFO
    {
        public int cbSize;
        public uint fMask;
        public nint hwnd;
        [MarshalAs(UnmanagedType.LPWStr)] public string? lpVerb;
        [MarshalAs(UnmanagedType.LPWStr)] public string lpFile;
        [MarshalAs(UnmanagedType.LPWStr)] public string? lpParameters;
        [MarshalAs(UnmanagedType.LPWStr)] public string? lpDirectory;
        public int nShow;
        public nint hInstApp;
        public nint lpIDList;
        [MarshalAs(UnmanagedType.LPWStr)] public string? lpClass;
        public nint hkeyClass;
        public uint dwHotKey;
        public nint hIconOrMonitor;
        public nint hProcess;
    }

    [DllImport("shell32.dll", CharSet = CharSet.Unicode)]
    private static extern int SHFileOperationW(ref SHFILEOPSTRUCT lpFileOp);

    [DllImport("shell32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool ShellExecuteExW(ref SHELLEXECUTEINFO lpExecInfo);
}
