using System.ComponentModel.DataAnnotations;
using System.Text;

namespace AuthService.API.DTOs;

// MaxLength broji znakove, a bcrypt bajtove: nasa slova (č, ć, š...) zauzimaju dva.
[AttributeUsage(AttributeTargets.Property)]
public sealed class MaxUtf8BytesAttribute(int bytes) : ValidationAttribute
{
    public override bool IsValid(object? value) => value is not string text || Encoding.UTF8.GetByteCount(text) <= bytes;
}
