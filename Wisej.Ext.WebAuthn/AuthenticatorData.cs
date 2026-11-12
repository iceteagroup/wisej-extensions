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

using System.ComponentModel;

namespace Wisej.Ext.WebAuthn
{
	/// <summary>
	/// Information about the authenticator.
	/// </summary>
	/// <remarks>
	/// Returned in <see cref="CredentialsResponse.AuthenticatorData"/>.
	/// <see cref="WebAuthn.CreateAsync"/> and <see cref="WebAuthn.GetAsync(string, PublicKeyCredentialDescriptor[], int)"/> fill
	/// <see cref="RPIDHash"/>, the flags (<see cref="UserPresent"/>, <see cref="UserVerified"/>, <see cref="BackupEligibility"/>,
	/// <see cref="BackupState"/>) and <see cref="Base64"/>; only <see cref="WebAuthn.CreateAsync"/> fills <see cref="PublicKey"/>.
	/// <see cref="RPIDHash"/> and the flags are read on the server from <see cref="Base64"/>, the raw authenticator data
	/// (the flags are byte 32). After <see cref="WebAuthn.GetAsync(string, PublicKeyCredentialDescriptor[], int)"/> these are the
	/// bytes the assertion signature covers, which <see cref="WebAuthn.Verify(PublicKey, CredentialsResponse, string, string, string, bool)"/>
	/// checks. After <see cref="WebAuthn.CreateAsync"/> nothing signs them unless the application verifies the attestation
	/// statement in <see cref="CredentialsResponse.AttestationObject"/>.
	/// See <see href="https://w3c.github.io/webauthn/#sctn-authenticator-data"/>.
	/// </remarks>
	/// <example>
	/// <code><![CDATA[
	/// CredentialsResponse response = await WebAuthn.GetAsync(challenge, allowCredentials, 60000);
	///
	/// // Require user verification (PIN or biometrics) in addition to the other checks.
	/// if (!WebAuthn.Verify(publicKey, response, challenge, "https://example.com", "example.com", requireUserVerification: true))
	/// {
	/// 	AlertBox.Show("The user was not verified by the authenticator.");
	/// 	return;
	/// }
	///
	/// // A synced passkey can be used on other devices.
	/// bool synced = response.AuthenticatorData.BackupState;
	/// ]]></code>
	/// </example>
	[ApiCategory("WebAuthn")]
	public class AuthenticatorData
	{
		/// <summary>
		/// Represents the SHA-256 hash of the Relying Party ID (RP ID) the credential is bound to.
		/// </summary>
		public byte[] RPIDHash { get; set; }

		/// <summary>
		/// Represents the public key received from the client. Only available in <see cref="WebAuthn.CreateAsync"/>.
		/// </summary>
		public PublicKey PublicKey { get; set; }

		/// <summary>
		/// Defines whether the user is said to be "present" (flag UP): the authenticator confirmed a user interaction, e.g. a touch.
		/// </summary>
		public bool UserPresent { get; set; }

		/// <summary>
		/// Defines whether the user is said to be "verified" (flag UV): the authenticator checked a PIN or a biometric.
		/// </summary>
		public bool UserVerified { get; set; }

		/// <summary>
		/// Defines whether the public key credential source is allowed to be backed up (flag BE), e.g. a synced passkey.
		/// </summary>
		public bool BackupEligibility { get; set; }

		/// <summary>
		/// Defines whether the public key credential source is currently backed up (flag BS). Always false when
		/// <see cref="BackupEligibility"/> is false.
		/// </summary>
		public bool BackupState { get; set; }

		/// <summary>
		/// The authenticator data in base64 format.
		/// </summary>
		public string Base64 { get; set; }
	}
}
