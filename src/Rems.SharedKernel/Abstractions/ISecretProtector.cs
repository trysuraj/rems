namespace Rems.SharedKernel.Abstractions;

/// <summary>
/// Protects sensitive values (identification numbers, BVN) at rest. Implementations
/// must be reversible for authorised readers but never store plaintext.
/// </summary>
public interface ISecretProtector
{
    string? Protect(string? plaintext);
    string? Unprotect(string? protectedValue);
}
