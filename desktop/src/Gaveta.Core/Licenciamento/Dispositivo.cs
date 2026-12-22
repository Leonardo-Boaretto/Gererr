using System.Runtime.Versioning;
using System.Security.Cryptography;
using System.Text;
using Microsoft.Win32;

namespace Gaveta.Core.Licenciamento;

/// <summary>
/// Identifica esta instalação do Windows pelo MachineGuid, que é criado na instalação
/// e muda quando o Windows é reinstalado. Ao servidor só vai um hash dele.
/// </summary>
public static class Dispositivo
{
    public static string CalcularHash(string machineGuid)
    {
        var texto = "gaveta-dispositivo-v1:" + machineGuid.Trim().ToLowerInvariant();
        return Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(texto)));
    }

    [SupportedOSPlatform("windows")]
    public static string HashDesteComputador() => CalcularHash(LerMachineGuid());

    [SupportedOSPlatform("windows")]
    public static string LerMachineGuid()
    {
        // Sempre pela visão de 64 bits: em processo 32 bits a visão padrão é redirecionada e não tem a chave.
        using var raiz = RegistryKey.OpenBaseKey(RegistryHive.LocalMachine, RegistryView.Registry64);
        using var chave = raiz.OpenSubKey(@"SOFTWARE\Microsoft\Cryptography");
        var valor = chave?.GetValue("MachineGuid") as string;
        if (string.IsNullOrWhiteSpace(valor))
            throw new InvalidOperationException("Não foi possível identificar este computador (MachineGuid ausente).");
        return valor;
    }
}
