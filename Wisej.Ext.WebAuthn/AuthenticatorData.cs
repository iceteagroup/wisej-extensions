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
	/// <see cref="WebAuthn.CreateAsync"/> and <see cref="WebAuthn.GetAsync(string, PublicKeyCredentialDescriptor[], int)"/> fill <see cref="RPIDHash"/>, the flags and
	/// <see cref="Base64"/>; <see cref="WebAuthn.CreateAsync"/> also fills <see cref="PublicKey"/>.
	/// <see cref="RPIDHash"/> and the flags are read on the server from <see cref="Base64"/>, the raw authenticator data
	/// (the flags are byte 32). After <see cref="WebAuthn.GetAsync(string, PublicKeyCredentialDescriptor[], int)"/> these are the bytes the assertion signature covers, which
	/// <see cref="WebAuthn.Verify(PublicKey, CredentialsResponse, string, string, string, bool)"/> checks. After <see cref="WebAuthn.CreateAsync"/> nothing signs them unless the application
	/// verifies the attestation statement in <see cref="CredentialsResponse.AttestationObject"/>.
	/// <See href="https://w3c.github.io/webauthn/#sctn-authenticator-data."/>
	/// </remarks>
	[ApiCategory("WebAuthn")]
	public class AuthenticatorData
	{
		/// <summary>
		/// Represents the SHA-256 hash of the Relying Party ID (RPID) the credential is scoped to.
		/// </summary>
		public byte[] RPIDHash { get; set; }

		/// <summary>
		/// Represents the public key received from the client. Only available in <see cref="WebAuthn.CreateAsync"/>.
		/// </summary>
		public PublicKey PublicKey { get; set; }

		/// <summary>
		/// Defines whether the user is said to be "present".
		/// </summary>
		public bool UserPresent { get; set; }

		/// <summary>
		/// Defines whether the user is said to be "verified".
		/// </summary>
		public bool UserVerified { get; set; }

		/// <summary>
		/// Defines whether the public key credential source is allowed to be backed up.
		/// </summary>
		public bool BackupEligibility { get; set; }

		/// <summary>
		/// The authenticator data in base64 format.
		/// </summary>
		public string Base64 { get; set; }
	}
}
