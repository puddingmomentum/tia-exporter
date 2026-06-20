using System;
using System.Security;
using Siemens.Engineering;

namespace TiaExporter.Openness.Access;

/// <summary>
/// Provides UMAC (User Management and Access Control) authentication
/// for TIA Portal projects that require credentials.
///
/// TIA Portal UMAC requires three fields on UmacCredentials:
///   - Type: UmacUserType.Project for local project users,
///           UmacUserType.Global for Windows/AD users
///   - Name: the username
///   - Password: via SetPassword(SecureString)
/// </summary>
public sealed class UmacAuthenticator
{
    private readonly string _username;
    private readonly string _password;

    public UmacAuthenticator(string username, string password)
    {
        _username = username ?? throw new ArgumentNullException(nameof(username));
        _password = password ?? throw new ArgumentNullException(nameof(password));
    }

    /// <summary>
    /// Creates a UmacDelegate that can be passed to Projects.Open().
    /// Sets Type=Project, Name=username, and Password on the UmacCredentials.
    /// </summary>
    public UmacDelegate CreateUmacDelegate()
    {
        return new UmacDelegate(Authenticate);
    }

    private void Authenticate(UmacCredentials umacCredentials)
    {
        umacCredentials.Type = UmacUserType.Project;
        umacCredentials.Name = _username;
        umacCredentials.SetPassword(ConvertToSecureString(_password));
    }

    private static SecureString ConvertToSecureString(string password)
    {
        var secureString = new SecureString();
        foreach (char c in password)
        {
            secureString.AppendChar(c);
        }
        secureString.MakeReadOnly();
        return secureString;
    }
}