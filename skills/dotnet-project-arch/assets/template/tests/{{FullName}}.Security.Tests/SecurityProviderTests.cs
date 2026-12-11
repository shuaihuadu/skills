namespace {{FullName}}.Security.Tests;

/// <summary>
/// 验证安全组件的格式、版本与配置边界。
/// </summary>
[TestClass]
public sealed class SecurityProviderTests
{
    private const string MasterKey = "{{ProductUpper}}_MASTER_KEY";
    private const string EncryptionVersion = "{{Product}}:Encryption:ActiveVersion";
    private const string HistoricalEncryptionKey = "{{Product}}:Encryption:Keys:v1";
    private const string IntegrityVersion = "{{Product}}:Integrity:ActiveVersion";
    private const string IntegrityKey = "{{Product}}:Integrity:Keys:h1";

    /// <summary>
    /// 验证 v1 密文布局、随机 nonce 和跨版本解密。
    /// </summary>
    [TestMethod]
    public void Encrypt_WhenActiveKeyChanges_DecryptsWithStoredVersion()
    {
        IConfiguration configuration = CreateConfiguration();
        AesGcmSymmetricEncryptionProvider original = new(new ConfigurationSymmetricKeyManager(configuration));
        byte[] plaintext = "test-secret"u8.ToArray();
        byte[] aad = "app|secrets|default|secret-1"u8.ToArray();

        EncryptedPayload payload = original.Encrypt(plaintext, aad);
        byte[] envelope = payload.Ciphertext;
        byte[] anotherEnvelope = original.Encrypt(plaintext, aad).Ciphertext;
        configuration[HistoricalEncryptionKey] = configuration[MasterKey];
        configuration[MasterKey] = EncodeKey(0x45);
        configuration[EncryptionVersion] = "v2";
        AesGcmSymmetricEncryptionProvider rotated = new(new ConfigurationSymmetricKeyManager(configuration));

        Assert.AreEqual("v1", payload.KeyVersion);
        Assert.AreEqual("v2", rotated.Encrypt(plaintext, aad).KeyVersion);
        Assert.AreEqual((byte)1, envelope[0]);
        Assert.HasCount(29 + plaintext.Length, envelope);
        Assert.IsFalse(envelope.AsSpan(1, 12).SequenceEqual(anotherEnvelope.AsSpan(1, 12)));
        using AesGcm aes = new(Convert.FromBase64String(EncodeKey(0x21)), 16);
        byte[] decoded = new byte[plaintext.Length];
        aes.Decrypt(envelope.AsSpan(1, 12), envelope.AsSpan(29), envelope.AsSpan(13, 16), decoded, aad);
        CollectionAssert.AreEqual(plaintext, decoded);
        CollectionAssert.AreEqual(plaintext, rotated.Decrypt(envelope, payload.KeyVersion, aad));
        Assert.ThrowsExactly<AuthenticationTagMismatchException>(() => rotated.Decrypt(envelope, "v2", aad));
    }

    /// <summary>
    /// 验证上下文绑定格式及错误密文不返回明文。
    /// </summary>
    [TestMethod]
    public void Decrypt_WhenContextOrEnvelopeIsInvalid_RejectsCiphertext()
    {
        AesGcmSymmetricEncryptionProvider provider = new(new ConfigurationSymmetricKeyManager(CreateConfiguration()));
        byte[] primaryAad = "app|secrets|scope-a|record-1|credentials"u8.ToArray();
        byte[] otherAad = "app|secrets|scope-b|record-1|credentials"u8.ToArray();
        byte[] differentRecordAad = "app|secrets|scope-a|record-2|credentials"u8.ToArray();
        EncryptedPayload payload = provider.Encrypt("test-secret"u8, primaryAad);
        string keyVersion = payload.KeyVersion;
        byte[] envelope = payload.Ciphertext;

        Assert.ThrowsExactly<AuthenticationTagMismatchException>(() => provider.Decrypt(envelope, keyVersion, otherAad));
        Assert.ThrowsExactly<AuthenticationTagMismatchException>(() => provider.Decrypt(envelope, keyVersion, differentRecordAad));
        Assert.ThrowsExactly<CryptographicException>(() => provider.Decrypt(envelope, "unknown", primaryAad));
        Assert.ThrowsExactly<CryptographicException>(() => provider.Decrypt(envelope.AsSpan(0, 28), keyVersion, primaryAad));
        envelope[13] ^= 1;
        Assert.ThrowsExactly<AuthenticationTagMismatchException>(() => provider.Decrypt(envelope, keyVersion, primaryAad));
        envelope[0] = 2;
        Assert.ThrowsExactly<CryptographicException>(() => provider.Decrypt(envelope, keyVersion, primaryAad));
    }

    /// <summary>
    /// 验证外部缓冲区和后续配置修改不会改变启动时的密钥快照。
    /// </summary>
    [TestMethod]
    public void GetKey_WhenCallerMutatesCopy_ReturnsUnchangedSnapshot()
    {
        IConfiguration configuration = CreateConfiguration();
        ConfigurationSymmetricKeyManager manager = new(configuration);

        CryptographicOperations.ZeroMemory(manager.GetKey("v1"));
        configuration[MasterKey] = EncodeKey(0x45);
        configuration[EncryptionVersion] = "v2";

        Assert.AreEqual("v1", manager.ActiveVersion);
        CollectionAssert.AreEqual(Convert.FromBase64String(EncodeKey(0x21)), manager.GetKey("v1"));
        Assert.ThrowsExactly<CryptographicException>(() => manager.GetKey("V1"));
    }

    /// <summary>
    /// 验证错误部署配置在服务注册时被拒绝，并且不披露输入值。
    /// </summary>
    /// <param name="key">待变更的配置项。</param>
    /// <param name="value">无效值。</param>
    /// <param name="diagnostic">应报告的配置路径。</param>
    [TestMethod]
    [DataRow(MasterKey, null, MasterKey)]
    [DataRow(MasterKey, "test-invalid-secret!", MasterKey)]
    [DataRow(MasterKey, "dGVzdA==", MasterKey)]
    [DataRow(EncryptionVersion, null, EncryptionVersion)]
    [DataRow(HistoricalEncryptionKey, "test-duplicate-secret!", "{{Product}}:Encryption:Keys")]
    [DataRow(IntegrityKey, "test-invalid-integrity-secret!", "{{Product}}:Integrity:Keys")]
    public void UseSecurity_WhenKeyConfigurationIsInvalid_RejectsRegistration(string key, string? value, string diagnostic)
    {
        // Arrange
        IConfiguration configuration = CreateConfiguration();
        configuration[key] = value;
        ServiceCollection services = new();
        {{Product}}Builder builder = services.Add{{Product}}(configuration);
        ServiceDescriptor[] initialServices = [.. services];

        // Act
        InvalidOperationException exception = Assert.ThrowsExactly<InvalidOperationException>(() => builder.UseSecurity());

        // Assert
        StringAssert.Contains(exception.Message, diagnostic);
        Assert.IsTrue(value is null || !exception.ToString().Contains(value, StringComparison.Ordinal));
        CollectionAssert.AreEqual(initialServices, services.ToArray());
    }

    /// <summary>
    /// 验证轮换只影响新签名，且历史验签不会接受篡改或未知版本。
    /// </summary>
    [TestMethod]
    public void Verify_WhenIntegrityKeyRotates_UsesOnlyRequestedVersion()
    {
        IConfiguration configuration = CreateConfiguration();
        HmacSha256IntegrityProvider original = new(configuration);
        byte[] message = "canonical-message-h1"u8.ToArray();
        byte[] signature = original.Sign(message, original.ActiveVersion);

        configuration[IntegrityVersion] = "h2";
        configuration["{{Product}}:Integrity:Keys:h2"] = EncodeKey(0x55);
        HmacSha256IntegrityProvider rotated = new(configuration);

        Assert.HasCount(32, signature);
        Assert.IsTrue(rotated.Verify(message, "h1", signature));
        Assert.IsFalse(rotated.Verify("modified-message-h1"u8, "h1", signature));
        Assert.IsFalse(rotated.Verify(message, "h2", signature));
        Assert.IsFalse(rotated.Verify(message, "unknown", signature));
        Assert.IsFalse(rotated.Verify(message, "h1", signature.AsSpan(1)));
        Assert.ThrowsExactly<InvalidOperationException>(() => rotated.Sign(message, "h1"));
    }

    /// <summary>
    /// 验证安全注册可正确提供加密、完整性签名以及标准 IdentityV3 密码哈希组件。
    /// </summary>
    [TestMethod]
    public void UseSecurity_WhenConfigured_RegistersCryptographyAndPasswordHashing()
    {
        // Arrange
        ServiceCollection services = new();
        {{Product}}Builder builder = services.Add{{Product}}(CreateConfiguration());
        PasswordHasher<object> previousHasher = new();
        object user = new();

        // Act
        builder.UseSecurity();
        using ServiceProvider provider = services.BuildServiceProvider();
        IPasswordHasher<object> hasher = provider.GetRequiredService<IPasswordHasher<object>>();
        string hash = hasher.HashPassword(user, "test-password");

        // Assert
        Assert.IsInstanceOfType<AesGcmSymmetricEncryptionProvider>(provider.GetRequiredService<ISymmetricEncryptionProvider>());
        Assert.IsInstanceOfType<HmacSha256IntegrityProvider>(provider.GetRequiredService<IDataIntegrityProvider>());
        byte[] encoded = Convert.FromBase64String(hash);
        Assert.AreEqual((byte)1, encoded[0]);
        Assert.AreEqual(210_000U, BinaryPrimitives.ReadUInt32BigEndian(encoded.AsSpan(5, 4)));
        Assert.AreEqual(PasswordVerificationResult.Success, hasher.VerifyHashedPassword(user, hash, "test-password"));
        Assert.AreEqual(PasswordVerificationResult.Failed, hasher.VerifyHashedPassword(user, hash, "wrong-password"));
        Assert.AreEqual(PasswordVerificationResult.SuccessRehashNeeded, hasher.VerifyHashedPassword(user, previousHasher.HashPassword(user, "test-password"), "test-password"));
    }

    private static IConfiguration CreateConfiguration() => new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
    {
        [MasterKey] = EncodeKey(0x21),
        [EncryptionVersion] = "v1",
        [IntegrityVersion] = "h1",
        [IntegrityKey] = EncodeKey(0x35)
    }).Build();

    private static string EncodeKey(byte value) => Convert.ToBase64String([.. Enumerable.Repeat(value, 32)]);
}
