///////////////////////////////////////////////////////////////////////////////
//
// (C) 2022 ICE TEA GROUP LLC - ALL RIGHTS RESERVED
//
// 
//
// ALL INFORMATION CONTAINED HEREIN IS, AND REMAINS
// THE PROPERTY OF ICE TEA GROUP LLC AND ITS SUPPLIERS, IF ANY.
// THE INTELLECTUAL PROPERTY AND TECHNICAL CONCEPTS CONTAINED
// HEREIN ARE PROPRIETARY TO ICE TEA GROUP LLC AND ITS SUPPLIERS
// AND MAY BE COVERED BY U.S. AND FOREIGN PATENTS, PATENT IN PROCESS, AND
// ARE PROTECTED BY TRADE SECRET OR COPYRIGHT LAW.
//
// DISSEMINATION OF THIS INFORMATION OR REPRODUCTION OF THIS MATERIAL
// IS STRICTLY FORBIDDEN UNLESS PRIOR WRITTEN PERMISSION IS OBTAINED
// FROM ICE TEA GROUP LLC.
//
///////////////////////////////////////////////////////////////////////////////

using System;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Threading.Tasks;
using Wisej.Web;
using System.ComponentModel;

namespace Wisej.Ext.WebAuthn
{
	/// <summary>
	/// Provides methods for creating and retrieving credentials from the client following
	/// the Web Authorization API standards.
	/// </summary>
	[ApiCategory("WebAuthn")]
	public static class WebAuthn
	{
		/// <summary>
		/// Checks whether the client device has a user-verifying platform authenticator available for use.
		/// </summary>
		/// <returns>True if the device has a user-verifying platform authenticator.</returns>
		public static async Task<bool> IsUserVerifyingPlatformAuthenticatorAvailableAsync()
		{
			return await CallAsync("isUserVerifyingPlatformAuthenticatorAvailable");
		}

		/// <summary>
		/// Creates new credentials for the client.
		/// </summary>
		/// <param name="challenge">Random string for validating the request.</param>
		/// <param name="rp">Relaying Party (rp), the organization responsible for registering and authenticating the user.</param>
		/// <param name="user">Information about the user currently registering.</param>
		/// <param name="publicKeyCredentialParameters">Array describing what public key types are acceptable to the server.</param>
		/// <param name="authenticatorSelection">"platform" (Windows Hello) vs "cross-platform" (Yubikey) required.</param>
		/// <param name="timeout">The time in milliseconds that the user has to respond to a prompt for registration.</param>
		/// <param name="attestation">allows servers to indicate how important the attestation data is to this registration event.</param>
		/// <returns>The client's credentials.</returns>
		/// <exception cref="ArgumentNullException"><paramref name="challenge"/>, <paramref name="rp"/>, <paramref name="user"/> or <see cref="PublicKeyCredentialUserEntity.Id"/> is null.</exception>
		/// <exception cref="Exception">The browser rejected the request, e.g. the user cancelled, the operation timed out, or <see cref="RelyingParty.ID"/> is not a registrable suffix of the page's host.</exception>
		/// <remarks>
		/// <see cref="CredentialsResponse.ClientData"/> and the flags and RP ID hash in <see cref="CredentialsResponse.AuthenticatorData"/>
		/// are read from the raw client data and authenticator data returned by the browser (<see cref="ClientData.Base64"/>
		/// and <see cref="AuthenticatorData.Base64"/>). Check that <see cref="ClientData.Type"/> is "webauthn.create" and that
		/// <see cref="ClientData.Challenge"/> and <see cref="ClientData.Origin"/> match this registration before storing the credential.
		/// <see cref="CredentialsResponse.AttestationObject"/> holds the raw attestation object for applications that verify attestation.
		/// Nothing else signs these values at registration.
		/// </remarks>
		public static async Task<CredentialsResponse> CreateAsync(
			string challenge,
			RelyingParty rp,
			PublicKeyCredentialUserEntity user,
			PublicKeyCredentialParameters[] publicKeyCredentialParameters,
			AuthenticatorSelectionCriteria authenticatorSelection,
			int timeout,
			AttestationConveyancePreference attestation)
		{
			if (challenge == null)
				throw new ArgumentNullException(nameof(challenge));
			if (rp == null)
				throw new ArgumentNullException(nameof(rp));
			if (user == null)
				throw new ArgumentNullException(nameof(user));
			if (user.Id == null)
				throw new ArgumentNullException(nameof(user), "The user ID is null.");
			if (publicKeyCredentialParameters == null)
				throw new ArgumentNullException(nameof(publicKeyCredentialParameters));

			// The browser expects the exact member names and values of the WebAuthn dictionaries;
			// the Wisej serializer would camel-case RelyingParty.ID to "iD" and
			// AuthenticatorAttachment.CrossPlatform to "crossPlatform", which the browser ignores.
			var result = await CallAsync("create",
				challenge,
				rp == null ? null : new { id = rp.ID, name = rp.Name },
				user == null ? null : new { id = user.Id, name = user.Name, displayName = user.DisplayName },
				publicKeyCredentialParameters.Select((entry) => new { type = entry.Type, alg = (int)entry.Alg }),
				ToClientValue(authenticatorSelection),
				timeout,
				ToClientValue(attestation));

			if (result is string)
			{
				throw new Exception(result);
			}
			else
			{
				// null when a cached browser script from before this version didn't send it: the flags, RP ID hash
				// and counter then stay unset, as before.
				var authData = FromBase64((string)result.authenticatorDataBase64);

				// read the client data from the raw clientDataJSON and the flags from the raw authenticator data,
				// not from the copies the browser script parsed. The public key comes from the attested credential data.
				return new CredentialsResponse
				{
					AuthenticatorData = ReadAuthenticatorData(authData, new AuthenticatorData
					{
						Base64 = result.authenticatorDataBase64,
						PublicKey = new PublicKey
						{
							CredentialID = result.authenticatorData.attestedCredentialData.credentialId,
							Data = result.authenticatorData.attestedCredentialData.publicKey
						}
					}),
					ClientData = ParseClientData((string)result.clientDataBase64),
					AttestationObject = result.attestationObjectBase64,
					SignatureCounter = ReadSignatureCounter(authData)
				};
			}
		}

		/// <summary>
		/// Gets the requested credentials from the client.
		/// </summary>
		/// <param name="challenge">Random string for validating the request.</param>
		/// <param name="allowCredentials">Which credential the server would like the user to authenticate with.</param>
		/// <param name="timeout">The time in milliseconds that the user has to respond to a prompt for registration.</param>
		/// <returns>A <see cref="CredentialsResponse"/> containing the signature, authenticator data, client data and user handle.</returns>
		/// <remarks>
		/// <para>
		/// Pass the response to <see cref="Verify(PublicKey, CredentialsResponse, string, string, string, bool)"/> together with
		/// the public key stored at registration and the challenge passed to this call. It checks the challenge, origin, RP ID and
		/// user presence on the data the authenticator signed, and then the signature.
		/// </para>
		/// <para>
		/// <see cref="CredentialsResponse.ClientData"/> and the flags and RP ID hash in <see cref="CredentialsResponse.AuthenticatorData"/>
		/// are read from the raw client data and authenticator data returned by the browser (<see cref="ClientData.Base64"/>
		/// and <see cref="AuthenticatorData.Base64"/>), the bytes covered by the signature.
		/// </para>
		/// <para>
		/// The browser uses the page's host as the Relying Party ID. If the credential was registered with a
		/// <see cref="RelyingParty.ID"/> that is a parent domain of the host, use
		/// <see cref="GetAsync(string, PublicKeyCredentialDescriptor[], int, string, ResidentKeyRequirement?)"/> and pass the same RP ID.
		/// </para>
		/// </remarks>
		public static Task<CredentialsResponse> GetAsync(
			string challenge,
			PublicKeyCredentialDescriptor[] allowCredentials,
			int timeout)
		{
			return GetAsync(challenge, allowCredentials, timeout, null, null);
		}

		/// <summary>
		/// Gets the requested credentials from the client, for the given Relying Party ID and user verification requirement.
		/// </summary>
		/// <param name="challenge">A base64-encoded random value generated by the server for validating the request.</param>
		/// <param name="allowCredentials">The credentials the server would like the user to authenticate with, or null to let the user choose a discoverable credential.</param>
		/// <param name="timeout">The time in milliseconds that the user has to respond to the prompt.</param>
		/// <param name="rpId">The Relying Party ID the credential was registered with (see <see cref="RelyingParty.ID"/>), or null to use the page's host.</param>
		/// <param name="userVerification">The Relying Party's user verification requirement, or null to let the browser decide ("preferred").</param>
		/// <returns>A <see cref="CredentialsResponse"/> containing the signature, authenticator data, client data and user handle.</returns>
		/// <exception cref="ArgumentNullException"><paramref name="challenge"/> is null.</exception>
		/// <exception cref="Exception">The browser rejected the request, e.g. the user cancelled, the operation timed out, or <paramref name="rpId"/> is not a registrable suffix of the page's host.</exception>
		/// <remarks>
		/// Pass the response to <see cref="Verify(PublicKey, CredentialsResponse, string, string, string, bool)"/> together with
		/// the public key stored at registration, the challenge passed to this call and the same RP ID (the page's host when
		/// <paramref name="rpId"/> is null). When <paramref name="userVerification"/> is <see cref="ResidentKeyRequirement.Required"/>,
		/// also require user verification there: the browser only enforces it on the authenticator.
		/// </remarks>
		/// <example>
		/// <code><![CDATA[
		/// // The passkey was registered by app.example.com with the RP ID "example.com".
		/// CredentialsResponse response = await WebAuthn.GetAsync(
		/// 	challenge, allowCredentials, 60000, "example.com", ResidentKeyRequirement.Required);
		///
		/// if (!WebAuthn.Verify(publicKey, response, challenge, "https://app.example.com", "example.com", requireUserVerification: true))
		/// 	throw new UnauthorizedAccessException();
		/// ]]></code>
		/// </example>
		public static async Task<CredentialsResponse> GetAsync(
			string challenge,
			PublicKeyCredentialDescriptor[] allowCredentials,
			int timeout,
			string rpId,
			ResidentKeyRequirement? userVerification)
		{
			if (challenge == null)
				throw new ArgumentNullException(nameof(challenge));

			var result = await CallAsync("get",
				challenge,
				allowCredentials?.Select((c) => new { id = c.Id, type = c.Type, transports = c.Transports?.Select((t) => ToClientValue(t)) }),
				timeout,
				String.IsNullOrEmpty(rpId) ? null : rpId,
				userVerification.HasValue ? ToClientValue(userVerification.Value) : null);

			if (result is string)
			{
				throw new Exception(result);
			}
			else
			{
				var authData = Convert.FromBase64String((string)result.authenticatorDataBase64);

				// read the client data and the authenticator data from the raw bytes the authenticator signed,
				// not from the copies the browser script parsed: the two are sent separately and only the raw
				// bytes are covered by the signature.
				return new CredentialsResponse
				{
					AuthenticatorData = ReadAuthenticatorData(authData, new AuthenticatorData
					{
						Base64 = result.authenticatorDataBase64
					}),
					ClientData = ParseClientData((string)result.clientDataBase64),
					UserHandle = result.userHandle,
					Signature = Convert.FromBase64String(result.signature),
					SignatureCounter = ReadSignatureCounter(authData),
				};
			}
		}

		/// <summary>
		/// Validates the given attestation against the provided public key.
		/// </summary>
		/// <param name="publicKey">The public key generated during registration.</param>
		/// <param name="authenticatorDataBase64">Authenticator data base64 encoded.</param>
		/// <param name="clientDataBase64">Client data base64 encoded.</param>
		/// <param name="signature">Authentication signature.</param>
		/// <returns>True if the signature is valid; false if it is invalid or malformed, or the key algorithm is not supported.</returns>
		/// <exception cref="NotImplementedException">The public key uses the <see cref="COSEAlgorithmIdentifier.EdDSA"/> algorithm.</exception>
		/// <exception cref="FormatException"><paramref name="authenticatorDataBase64"/> or <paramref name="clientDataBase64"/> is not valid base64.</exception>
		/// <exception cref="ArgumentNullException"><paramref name="publicKey"/>, <paramref name="authenticatorDataBase64"/> or <paramref name="clientDataBase64"/> is null.</exception>
		/// <remarks>
		/// This method only checks the signature. It doesn't check that the signed client data holds the challenge issued
		/// for this sign-in, the expected origin or the expected RP ID, so on its own it doesn't stop a replayed assertion.
		/// Use <see cref="Verify(PublicKey, CredentialsResponse, string, string, string, bool)"/>, which makes those checks and then calls this method.
		/// </remarks>
		public static bool Validate(
			PublicKey publicKey,
			string authenticatorDataBase64,
			string clientDataBase64,
			byte[] signature)
		{
			if (publicKey == null)
				throw new ArgumentNullException(nameof(publicKey));
			if (authenticatorDataBase64 == null)
				throw new ArgumentNullException(nameof(authenticatorDataBase64));
			if (clientDataBase64 == null)
				throw new ArgumentNullException(nameof(clientDataBase64));

			switch (publicKey.Algorithm)
			{
				case COSEAlgorithmIdentifier.ES256:
					return ValidateES256Signature(publicKey, clientDataBase64, authenticatorDataBase64, signature);

				case COSEAlgorithmIdentifier.EdDSA:
					return ValidateEdDSA(publicKey, clientDataBase64, authenticatorDataBase64, signature);

				case COSEAlgorithmIdentifier.RS256:
					return ValidateRS256(publicKey, clientDataBase64, authenticatorDataBase64, signature);

				default:
					return false;
			}
		}

		/// <summary>
		/// Verifies an assertion returned by <see cref="GetAsync(string, PublicKeyCredentialDescriptor[], int)"/>: checks the signed client data and authenticator data
		/// against the expected challenge, origin and relying party, and then validates the signature.
		/// </summary>
		/// <param name="publicKey">The public key stored at registration.</param>
		/// <param name="response">The response returned by <see cref="GetAsync(string, PublicKeyCredentialDescriptor[], int)"/>.</param>
		/// <param name="challenge">The base64-encoded challenge passed to <see cref="GetAsync(string, PublicKeyCredentialDescriptor[], int)"/> for this sign-in. Use a new random challenge for every sign-in.</param>
		/// <param name="origin">The expected origin: scheme, host and port, for example "https://example.com".</param>
		/// <param name="rpId">The relying party ID the credential was registered for, for example "example.com".</param>
		/// <param name="requireUserVerification">True to also require the user verification flag (PIN or biometrics).</param>
		/// <returns>True if every check passes and the signature is valid; otherwise false.</returns>
		/// <exception cref="ArgumentNullException"><paramref name="publicKey"/> or <paramref name="response"/> is null, or <paramref name="challenge"/>, <paramref name="origin"/> or <paramref name="rpId"/> is null or empty.</exception>
		/// <remarks>
		/// <para>
		/// Every check reads <see cref="ClientData.Base64"/> and <see cref="AuthenticatorData.Base64"/>, the bytes the authenticator
		/// signed: the type is "webauthn.get", the challenge is the one issued, the origin matches, the assertion wasn't made in a
		/// cross-origin frame, the RP ID hash is the SHA-256 of <paramref name="rpId"/>, the user was present and, when required,
		/// verified. Then <see cref="Validate"/> checks the signature.
		/// </para>
		/// <para>
		/// The signature counter isn't checked here, because it needs the value stored for the credential. When either
		/// <see cref="CredentialsResponse.SignatureCounter"/> or the stored value isn't zero, the new value must be greater;
		/// store it after a successful sign-in.
		/// </para>
		/// </remarks>
		/// <example>
		/// <code><![CDATA[
		/// CredentialsResponse response = await WebAuthn.GetAsync(challenge, allowCredentials, 60000);
		/// var publicKey = new PublicKey(LoadPublicKeyJson(userId));
		///
		/// if (!WebAuthn.Verify(publicKey, response, challenge, "https://example.com", "example.com", requireUserVerification: true))
		/// 	throw new UnauthorizedAccessException("Passkey sign-in failed.");
		/// ]]></code>
		/// </example>
		public static bool Verify(
			PublicKey publicKey,
			CredentialsResponse response,
			string challenge,
			string origin,
			string rpId,
			bool requireUserVerification = false)
		{
			return Verify(publicKey, response, challenge, origin, rpId, out _, requireUserVerification);
		}

		/// <summary>
		/// Verifies an assertion returned by <see cref="GetAsync(string, PublicKeyCredentialDescriptor[], int)"/> and returns the reason when it fails.
		/// </summary>
		/// <param name="publicKey">The public key stored at registration.</param>
		/// <param name="response">The response returned by <see cref="GetAsync(string, PublicKeyCredentialDescriptor[], int)"/>.</param>
		/// <param name="challenge">The base64-encoded challenge passed to <see cref="GetAsync(string, PublicKeyCredentialDescriptor[], int)"/> for this sign-in.</param>
		/// <param name="origin">The expected origin: scheme, host and port, for example "https://example.com".</param>
		/// <param name="rpId">The relying party ID the credential was registered for, for example "example.com".</param>
		/// <param name="failure">The reason the verification failed, or null when it succeeded. Meant for logs, not for the user.</param>
		/// <param name="requireUserVerification">True to also require the user verification flag (PIN or biometrics).</param>
		/// <returns>True if every check passes and the signature is valid; otherwise false.</returns>
		/// <exception cref="ArgumentNullException"><paramref name="publicKey"/> or <paramref name="response"/> is null, or <paramref name="challenge"/>, <paramref name="origin"/> or <paramref name="rpId"/> is null or empty.</exception>
		/// <remarks>
		/// See <see cref="Verify(PublicKey, CredentialsResponse, string, string, string, bool)"/>.
		/// </remarks>
		public static bool Verify(
			PublicKey publicKey,
			CredentialsResponse response,
			string challenge,
			string origin,
			string rpId,
			out string failure,
			bool requireUserVerification = false)
		{
			if (publicKey == null)
				throw new ArgumentNullException(nameof(publicKey));
			if (response == null)
				throw new ArgumentNullException(nameof(response));
			if (String.IsNullOrEmpty(challenge))
				throw new ArgumentNullException(nameof(challenge));
			if (String.IsNullOrEmpty(origin))
				throw new ArgumentNullException(nameof(origin));
			if (String.IsNullOrEmpty(rpId))
				throw new ArgumentNullException(nameof(rpId));

			var expectedChallenge = FromBase64Url(challenge);
			byte[] expectedRpIdHash;
			using (var sha256 = SHA256.Create())
				expectedRpIdHash = sha256.ComputeHash(Encoding.UTF8.GetBytes(rpId));

			// parse the signed bytes again: the response object may have been modified after GetAsync returned it.
			ClientData clientData;
			byte[] authData;
			try
			{
				clientData = ParseClientData(response.ClientData?.Base64);
				authData = FromBase64(response.AuthenticatorData?.Base64);
			}
			catch (Exception)
			{
				failure = "The client data or the authenticator data is malformed.";
				return false;
			}

			// the authenticator data is at least 37 bytes: RP ID hash (32), flags (1), signature counter (4).
			if (authData == null || authData.Length < 37)
			{
				failure = "The client data or the authenticator data is malformed.";
				return false;
			}

			var authenticatorData = ReadAuthenticatorData(authData, new AuthenticatorData());

			if (clientData.Type != "webauthn.get")
				failure = "The client data type is not \"webauthn.get\".";
			else if (!FixedTimeEquals(clientData.Challenge, expectedChallenge))
				failure = "The challenge is not the one issued for this sign-in.";
			else if (!String.Equals(clientData.Origin, origin.TrimEnd('/'), StringComparison.Ordinal))
				failure = "The origin does not match.";
			else if (clientData.CrossOrigin)
				failure = "The assertion was made in a cross-origin frame.";
			else if (!FixedTimeEquals(authenticatorData.RPIDHash, expectedRpIdHash))
				failure = "The RP ID hash does not match.";
			else if (!authenticatorData.UserPresent)
				failure = "The user presence flag is not set.";
			else if (requireUserVerification && !authenticatorData.UserVerified)
				failure = "The user verification flag is not set.";
			else
			{
				bool valid;
				try
				{
					valid = Validate(publicKey, response.AuthenticatorData.Base64, response.ClientData.Base64, response.Signature);
				}
				catch (Exception)
				{
					valid = false;
				}

				failure = valid ? null : "The signature is not valid.";
			}

			return failure == null;
		}

		/// <summary>
		/// Validates an ES256 signature.
		/// </summary>
		/// <param name="publicKey">The public key generated during registration.</param>
		/// <param name="clientDataBase64">Client data base64 encoded.</param>
		/// <param name="authenticatorDataBase64">Authenticator data base64 encoded.</param>
		/// <param name="signature">Authentication signature.</param>
		/// <returns></returns>
		private static bool ValidateES256Signature(
			PublicKey publicKey,
			string clientDataBase64,
			string authenticatorDataBase64,
			byte[] signature)
		{
			// the authenticator returns the signature DER-encoded; ECDsa.VerifyData wants r || s.
			var rawSignature = DeserializeSignature(signature);
			if (rawSignature == null)
				return false;

			// parse public key data from client.
			var x = publicKey.Data["-2"];
			var y = publicKey.Data["-3"];

			var hasher = SHA256.Create();

			// let hash be the result of computing a hash over the cData using SHA-256.
			var clientDataBytes = Convert.FromBase64String(clientDataBase64);
			var hash = hasher.ComputeHash(clientDataBytes);

			// using the credential public key looked up in step 3, verify that sig is a valid signature over the binary concatenation of aData and hash.
			byte[] authenticatorData = Convert.FromBase64String(authenticatorDataBase64);
			var signatureBase = new byte[authenticatorData.Length + hash.Length];
			authenticatorData.CopyTo(signatureBase, 0);
			hash.CopyTo(signatureBase, authenticatorData.Length);

			var ecDsa = ECDsa.Create(new ECParameters
			{
				Curve = ECCurve.NamedCurves.nistP256,
				Q = new ECPoint
				{
					X = Convert.FromBase64String(x),
					Y = Convert.FromBase64String(y),
				}
			});

			return ecDsa.VerifyData(signatureBase, rawSignature, HashAlgorithmName.SHA256);
		}

		/// <summary>
		/// TODO: Validates an EdDSA signature.
		/// </summary>
		/// <param name="publicKey">The public key generated during registration.</param>
		/// <param name="clientDataBase64">Client data base64 encoded.</param>
		/// <param name="authenticatorDataBase64">Authenticator data base64 encoded.</param>
		/// <param name="signature">Authentication signature.</param>
		/// <returns></returns>
		/// <exception cref="NotImplementedException"></exception>
		private static bool ValidateEdDSA(
			PublicKey publicKey,
			string clientDataBase64,
			string authenticatorDataBase64,
			byte[] signature)
		{
			throw new NotImplementedException();
		}

		/// <summary>
		/// Validates an RS256 signature.
		/// </summary>
		/// <param name="publicKey">The public key data received from the client upon registration.</param>
		/// <param name="clientDataBase64">Client data base64 encoded.</param>
		/// <param name="authenticatorDataBase64">Authenticator data base64 encoded.</param>
		/// <param name="signature">Authentication signature.</param>
		/// <returns></returns>
		private static bool ValidateRS256(
			PublicKey publicKey,
			string clientDataBase64,
			string authenticatorDataBase64,
			byte[] signature)
		{
			if (signature == null || signature.Length == 0)
				return false;

			// parse public key data from client.
			var keyType = publicKey.Data["1"];
			var modulus = publicKey.Data["-1"];
			var exponent = publicKey.Data["-2"];

			RSACryptoServiceProvider rsa = new RSACryptoServiceProvider();
			rsa.ImportParameters(new RSAParameters
			{
				Modulus = Convert.FromBase64String(modulus),
				Exponent = Convert.FromBase64String(exponent)
			});

			RSAPKCS1SignatureDeformatter rsaDeformatter = new RSAPKCS1SignatureDeformatter(rsa);

			rsaDeformatter.SetHashAlgorithm("SHA256");

			// get client data json hash.
			var hasher = SHA256.Create();
			var clientData = Convert.FromBase64String(clientDataBase64);

			var clientDataHash = hasher.ComputeHash(clientData);

			// combine authenticator data with client data hash.
			var authenticatorData = Convert.FromBase64String(authenticatorDataBase64);
			var signatureBase = new byte[authenticatorData.Length + clientDataHash.Length];

			authenticatorData.CopyTo(signatureBase, 0);
			clientDataHash.CopyTo(signatureBase, authenticatorData.Length);

			return rsaDeformatter.VerifySignature(hasher.ComputeHash(signatureBase), signature);
		}

		/// <summary>
		/// Converts a DER-encoded ECDSA signature (RFC 3279: SEQUENCE { INTEGER r, INTEGER s })
		/// to the fixed-size r || s format that <see cref="ECDsa.VerifyData(byte[], byte[], HashAlgorithmName)"/> expects.
		/// </summary>
		/// <param name="signature">The DER-encoded ECDSA signature.</param>
		/// <returns>The 64-byte r || s signature, or null if <paramref name="signature"/> is not a well-formed P-256 signature.</returns>
		/// <remarks>
		/// DER integers are minimal: a value with a high first bit gets a leading 0x00 sign byte, and a
		/// value below 2^248 is encoded in fewer than 32 bytes. Each of r and s is therefore left-padded
		/// to 32 bytes; without the padding roughly one genuine signature in 128 would fail to verify.
		/// </remarks>
		private static byte[] DeserializeSignature(byte[] signature)
		{
			if (signature == null || signature.Length < 8 || signature[0] != 0x30)
				return null;

			int pos = 1;
			int length = ReadDerLength(signature, ref pos);
			if (length < 0 || pos + length != signature.Length)
				return null;

			var r = ReadDerUnsignedInteger(signature, ref pos, 32);
			var s = ReadDerUnsignedInteger(signature, ref pos, 32);
			if (r == null || s == null || pos != signature.Length)
				return null;

			var rawSignature = new byte[64];
			r.CopyTo(rawSignature, 32 - r.Length);
			s.CopyTo(rawSignature, 64 - s.Length);
			return rawSignature;
		}

		/// <summary>
		/// Reads a DER length (short form, or long form of up to two bytes) at <paramref name="pos"/>.
		/// </summary>
		/// <returns>The length, or -1 if the data ends before the length does.</returns>
		private static int ReadDerLength(byte[] data, ref int pos)
		{
			if (pos >= data.Length)
				return -1;

			int first = data[pos++];
			if (first < 0x80)
				return first;

			int count = first & 0x7F;
			if (count == 0 || count > 2 || pos + count > data.Length)
				return -1;

			int length = 0;
			for (int i = 0; i < count; i++)
				length = (length << 8) | data[pos++];

			return length;
		}

		/// <summary>
		/// Reads a DER INTEGER at <paramref name="pos"/> and returns its magnitude without leading zero bytes.
		/// </summary>
		/// <returns>The big-endian magnitude, or null if the element is malformed, negative, or longer than <paramref name="maxLength"/> bytes.</returns>
		private static byte[] ReadDerUnsignedInteger(byte[] data, ref int pos, int maxLength)
		{
			if (pos >= data.Length || data[pos++] != 0x02)
				return null;

			int length = ReadDerLength(data, ref pos);
			if (length <= 0 || pos + length > data.Length)
				return null;

			int start = pos;
			pos += length;

			// r and s are positive: a high first bit without a 0x00 sign byte is not a valid value.
			if ((data[start] & 0x80) != 0)
				return null;

			while (length > 1 && data[start] == 0)
			{
				start++;
				length--;
			}

			if (length > maxLength)
				return null;

			var value = new byte[length];
			Array.Copy(data, start, value, 0, length);
			return value;
		}

		/// <summary>
		/// Decodes a base64url value (RFC 4648 section 5), with or without padding.
		/// </summary>
		/// <remarks>
		/// The browser returns clientData.challenge base64url-encoded without padding,
		/// which <see cref="Convert.FromBase64String(string)"/> cannot decode directly.
		/// Standard base64 input is also accepted.
		/// </remarks>
		/// <param name="value">The base64url-encoded value.</param>
		/// <returns>The decoded bytes.</returns>
		private static byte[] FromBase64Url(string value)
		{
			if (value == null)
				return null;

			var s = value.Replace('-', '+').Replace('_', '/');
			switch (s.Length % 4)
			{
				case 2: s += "=="; break;
				case 3: s += "="; break;
			}
			return Convert.FromBase64String(s);
		}

		/// <summary>
		/// Decodes a base64 value, or returns null when it's null or empty.
		/// </summary>
		private static byte[] FromBase64(string value)
		{
			return String.IsNullOrEmpty(value) ? null : Convert.FromBase64String(value);
		}

		/// <summary>
		/// Compares two byte arrays in constant time.
		/// </summary>
		private static bool FixedTimeEquals(byte[] a, byte[] b)
		{
			if (a == null || b == null || a.Length != b.Length)
				return false;

			var diff = 0;
			for (var i = 0; i < a.Length; i++)
				diff |= a[i] ^ b[i];

			return diff == 0;
		}

		/// <summary>
		/// Builds the <see cref="ClientData"/> from the raw clientDataJSON returned by the browser.
		/// </summary>
		/// <remarks>
		/// See: <see href="https://w3c.github.io/webauthn/#dictionary-client-data"/>.
		/// </remarks>
		/// <param name="clientDataBase64">The base64-encoded clientDataJSON.</param>
		/// <returns>The client data; only <see cref="ClientData.Base64"/> is set when the value is empty.</returns>
		private static ClientData ParseClientData(string clientDataBase64)
		{
			var clientData = new ClientData { Base64 = clientDataBase64 };

			var bytes = FromBase64(clientDataBase64);
			if (bytes == null)
				return clientData;

			var json = JSON.Parse(Encoding.UTF8.GetString(bytes));
			clientData.Type = (string)json.type;
			clientData.Origin = (string)json.origin;
			clientData.CrossOrigin = json.crossOrigin == true;

			var challenge = (string)json.challenge;
			if (challenge != null)
				clientData.Challenge = FromBase64Url(challenge);

			return clientData;
		}

		/// <summary>
		/// Fills <see cref="AuthenticatorData.RPIDHash"/> and the flags of <paramref name="data"/> from the raw authenticator data.
		/// </summary>
		/// <remarks>
		/// The flags byte is byte 32: bit 0 UP (user present), bit 2 UV (user verified), bit 3 BE (backup eligible), bit 4 BS (backup state).
		/// Bit 1 is reserved. See: <see href="https://w3c.github.io/webauthn/#sctn-authenticator-data"/>.
		/// The flags are read here, from the bytes the authenticator signed, rather than taken from the browser script.
		/// </remarks>
		/// <param name="authData">The raw authenticator data.</param>
		/// <param name="data">The instance to fill.</param>
		/// <returns><paramref name="data"/>.</returns>
		private static AuthenticatorData ReadAuthenticatorData(byte[] authData, AuthenticatorData data)
		{
			if (authData == null || authData.Length < 33)
				return data;

			var rpIdHash = new byte[32];
			Array.Copy(authData, 0, rpIdHash, 0, 32);
			data.RPIDHash = rpIdHash;

			var flags = authData[32];
			data.UserPresent = (flags & 0x01) != 0;
			data.UserVerified = (flags & 0x04) != 0;
			data.BackupEligibility = (flags & 0x08) != 0;
			data.BackupState = (flags & 0x10) != 0;

			return data;
		}

		/// <summary>
		/// Reads the unsigned 32-bit big-endian signature counter (bytes 33-36) from the authenticator data.
		/// </summary>
		/// <remarks>
		/// See: <see href="https://w3c.github.io/webauthn/#sctn-authenticator-data"/>.
		/// Values above <see cref="int.MaxValue"/> wrap because <see cref="CredentialsResponse.SignatureCounter"/> is an <see cref="int"/>.
		/// </remarks>
		/// <param name="authData">The raw authenticator data.</param>
		/// <returns>The signature counter, or 0 if the data is too short.</returns>
		private static int ReadSignatureCounter(byte[] authData)
		{
			if (authData == null || authData.Length < 37)
				return 0;

			return unchecked((int)(
				(uint)authData[33] << 24 |
				(uint)authData[34] << 16 |
				(uint)authData[35] << 8 |
				authData[36]));
		}

		#region Wisej Implementation

		private static Task<dynamic> CallAsync(string method, params object[] args)
		{
			return Application.CallAsync($"wisej.ext.WebAuthn.{method}", args);
		}

		// The values below are the spec's enumeration strings (https://w3c.github.io/webauthn/#enumdef-authenticatorattachment, ...).
		// They are mapped by hand because the serializer's camel-casing of the .NET names does not produce them.

		private static object ToClientValue(AuthenticatorSelectionCriteria selection)
		{
			if (selection == null)
				return null;

			return new
			{
				authenticatorAttachment = ToClientValue(selection.AuthenticatorAttachment),
				// "" is not a valid ResidentKeyRequirement: the browser script drops null members.
				residentKey = String.IsNullOrEmpty(selection.ResidentKey) ? null : selection.ResidentKey,
				requireResidentKey = selection.RequireResidentKey,
				userVerification = ToClientValue(selection.UserVerification)
			};
		}

		private static string ToClientValue(AuthenticatorAttachment attachment)
		{
			return attachment == AuthenticatorAttachment.CrossPlatform ? "cross-platform" : "platform";
		}

		private static string ToClientValue(ResidentKeyRequirement requirement)
		{
			// "discouraged", "preferred", "required"
			return requirement.ToString().ToLowerInvariant();
		}

		private static string ToClientValue(AttestationConveyancePreference preference)
		{
			// "none", "indirect", "direct", "enterprise"
			return preference.ToString().ToLowerInvariant();
		}

		private static string ToClientValue(AuthenticatorTransport transport)
		{
			// "usb", "ble", "nfc", "internal"
			return transport.ToString().ToLowerInvariant();
		}

		#endregion

	}
}