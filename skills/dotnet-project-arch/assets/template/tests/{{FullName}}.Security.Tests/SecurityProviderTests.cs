namespace {{FullName}}.Security.Tests;

/// <summary>
/// 验证安全组件的格式、版本与配置边界。
/// </summary>
[TestClass]
public sealed class SecurityProviderTests
{
    private const string MasterKey = "{{Product}}:Security:Encryption:MasterKey";
    private const string EncryptionVersion = "{{Product}}:Security:Encryption:ActiveVersion";
    private const string HistoricalEncryptionKey = "{{Product}}:Security:Encryption:Keys:v1";
    private const string IntegrityVersion = "{{Product}}:Security:Integrity:ActiveVersion";
    private const string IntegrityKey = "{{Product}}:Security:Integrity:Keys:h1";
    private const string EncryptionProvider = "{{Product}}:Providers:SymmetricEncryptionProvider";
    private const string IntegrityProvider = "{{Product}}:Providers:DataIntegrityProvider";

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
    [DataRow(HistoricalEncryptionKey, "test-duplicate-secret!", "{{Product}}:Security:Encryption:Keys")]
    [DataRow(IntegrityKey, "test-invalid-integrity-secret!", "{{Product}}:Security:Integrity:Keys")]
    [DataRow(IntegrityKey, null, "{{Product}}:Security:Integrity:Keys")]
    [DataRow(IntegrityKey, "dGVzdA==", "{{Product}}:Security:Integrity:Keys")]
    [DataRow(IntegrityVersion, null, IntegrityVersion)]
    public void UseCryptography_WhenKeyConfigurationIsInvalid_RejectsRegistration(string key, string? value, string diagnostic)
    {
        // Arrange
        IConfiguration configuration = CreateConfiguration();
        configuration[key] = value;
        ServiceCollection services = new();
        {{Product}}Builder builder = services.Add{{Product}}(configuration);
        ServiceDescriptor[] initialServices = [.. services];
        Action register = key.StartsWith("{{Product}}:Security:Encryption:", StringComparison.Ordinal)
            ? () => builder.UseSymmetricEncryption()
            : () => builder.UseDataIntegrity();

        // Act
        InvalidOperationException exception = Assert.ThrowsExactly<InvalidOperationException>(register);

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
        configuration["{{Product}}:Security:Integrity:Keys:h2"] = EncodeKey(0x55);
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
    /// 验证独立的安全提供程序可以一起组装。
    /// </summary>
    [TestMethod]
    public void UseProviders_WhenConfigured_RegistersCryptography()
    {
        // Arrange
        ServiceCollection services = new();
        {{Product}}Builder builder = services.Add{{Product}}(CreateConfiguration());
        // Act
        builder.UseSymmetricEncryption().UseDataIntegrity();
        using ServiceProvider provider = services.BuildServiceProvider();

        // Assert
        Assert.IsInstanceOfType<AesGcmSymmetricEncryptionProvider>(provider.GetRequiredService<ISymmetricEncryptionProvider>());
        Assert.IsInstanceOfType<HmacSha256IntegrityProvider>(provider.GetRequiredService<IDataIntegrityProvider>());
        Assert.IsNull(provider.GetService<IPasswordHasher<object>>());
    }

    /// <summary>验证密码哈希不依赖任何加密或完整性密钥。</summary>
    [TestMethod]
    public void AddPasswordHashing_WhenNoKeysConfigured_RegistersIdentityV3()
    {
        ServiceCollection services = new();
        services.AddPasswordHashing();
        using ServiceProvider provider = services.BuildServiceProvider();
        IPasswordHasher<object> hasher = provider.GetRequiredService<IPasswordHasher<object>>();
        PasswordHasher<object> previousHasher = new();
        object user = new();
        string hash = hasher.HashPassword(user, "test-password");

        byte[] encoded = Convert.FromBase64String(hash);
        Assert.AreEqual((byte)1, encoded[0]);
        Assert.AreEqual(210_000U, BinaryPrimitives.ReadUInt32BigEndian(encoded.AsSpan(5, 4)));
        Assert.AreEqual(PasswordVerificationResult.Success, hasher.VerifyHashedPassword(user, hash, "test-password"));
        Assert.AreEqual(PasswordVerificationResult.Failed, hasher.VerifyHashedPassword(user, hash, "wrong-password"));
        Assert.AreEqual(PasswordVerificationResult.SuccessRehashNeeded, hasher.VerifyHashedPassword(user, previousHasher.HashPassword(user, "test-password"), "test-password"));
    }

    /// <summary>
    /// 验证缺省或显式选择只注册自身能力，不读取另一能力的无效配置。
    /// </summary>
    /// <param name="encryption">是否注册对称加密。</param>
    /// <param name="selection">提供程序选择项，空值表示未指定。</param>
    [TestMethod]
    [DataRow(true, null)]
    [DataRow(true, "Default")]
    [DataRow(true, "AesGcm")]
    [DataRow(false, null)]
    [DataRow(false, "Default")]
    [DataRow(false, "HmacSha256")]
    public void UseCryptography_WhenSelected_RegistersOnlyRequestedCapability(bool encryption, string? selection)
    {
        // Arrange
        IConfiguration configuration = CreateConfiguration();
        configuration[encryption ? EncryptionProvider : IntegrityProvider] = selection;
        configuration[encryption ? IntegrityProvider : EncryptionProvider] = "unsupported-unused-provider";
        configuration[encryption ? IntegrityVersion : EncryptionVersion] = null;
        configuration[encryption ? IntegrityKey : MasterKey] = "invalid-unused-secret";
        ServiceCollection services = new();
        {{Product}}Builder builder = services.Add{{Product}}(configuration);

        // Act
        {{Product}}Builder result = encryption ? builder.UseSymmetricEncryption() : builder.UseDataIntegrity();
        using ServiceProvider provider = services.BuildServiceProvider();

        // Assert
        Assert.AreSame(builder, result);
        Assert.IsNull(provider.GetService<IPasswordHasher<object>>());
        if (encryption)
        {
            ISymmetricEncryptionProvider cipher = provider.GetRequiredService<ISymmetricEncryptionProvider>();
            Assert.IsInstanceOfType<AesGcmSymmetricEncryptionProvider>(cipher);
            Assert.AreSame(cipher, provider.GetRequiredService<ISymmetricEncryptionProvider>());
            Assert.IsNull(provider.GetService<IDataIntegrityProvider>());
            EncryptedPayload payload = cipher.Encrypt("test-secret"u8, "test-context"u8);
            CollectionAssert.AreEqual("test-secret"u8.ToArray(), cipher.Decrypt(payload.Ciphertext, payload.KeyVersion, "test-context"u8));
        }
        else
        {
            IDataIntegrityProvider integrity = provider.GetRequiredService<IDataIntegrityProvider>();
            Assert.IsInstanceOfType<HmacSha256IntegrityProvider>(integrity);
            Assert.AreSame(integrity, provider.GetRequiredService<IDataIntegrityProvider>());
            Assert.IsNull(provider.GetService<ISymmetricEncryptionProvider>());
            Assert.IsNull(provider.GetService<ISymmetricKeyManager>());
            byte[] signature = integrity.Sign("test-message"u8, integrity.ActiveVersion);
            Assert.IsTrue(integrity.Verify("test-message"u8, integrity.ActiveVersion, signature));
        }
    }

    /// <summary>
    /// 验证未知名称和未实现的数值选择会在添加任何能力组件前被拒绝。
    /// </summary>
    /// <param name="encryption">是否注册对称加密。</param>
    /// <param name="selection">无效的提供程序选择项。</param>
    /// <param name="exceptionType">应抛出的异常类型。</param>
    [TestMethod]
    [DataRow(true, "Unknown", typeof(InvalidOperationException))]
    [DataRow(true, "HmacSha256", typeof(InvalidOperationException))]
    [DataRow(true, "99", typeof(NotSupportedException))]
    [DataRow(true, "-1", typeof(NotSupportedException))]
    [DataRow(false, "Unknown", typeof(InvalidOperationException))]
    [DataRow(false, "AesGcm", typeof(InvalidOperationException))]
    [DataRow(false, "99", typeof(NotSupportedException))]
    [DataRow(false, "-1", typeof(NotSupportedException))]
    public void UseCryptography_WhenSelectionIsUnsupported_RejectsRegistration(bool encryption, string selection, Type exceptionType)
    {
        // Arrange
        IConfiguration configuration = CreateConfiguration();
        configuration[encryption ? EncryptionProvider : IntegrityProvider] = selection;
        ServiceCollection services = new();
        {{Product}}Builder builder = services.Add{{Product}}(configuration);
        ServiceDescriptor[] initialServices = [.. services];
        Action register = encryption ? () => builder.UseSymmetricEncryption() : () => builder.UseDataIntegrity();

        // Act
        Exception exception = Assert.Throws<Exception>(register, "Unsupported selection must fail.");

        // Assert
        Assert.AreEqual(exceptionType, exception.GetType());
        CollectionAssert.AreEqual(initialServices, services.ToArray());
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
