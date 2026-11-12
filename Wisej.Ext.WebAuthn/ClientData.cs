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
	/// The client data represents the contextual bindings of both the WebAuthn Relying Party and the client.
	/// </summary>
	/// <remarks>
	/// Returned in <see cref="CredentialsResponse.ClientData"/> by <see cref="WebAuthn.CreateAsync"/> and
	/// <see cref="WebAuthn.GetAsync(string, PublicKeyCredentialDescriptor[], int)"/>.
	/// <see cref="Type"/>, <see cref="Origin"/>, <see cref="Challenge"/> and <see cref="CrossOrigin"/> are read on the server
	/// from <see cref="Base64"/>, the raw clientDataJSON returned by the browser. They can be trusted only once a signature over it
	/// is checked: after <see cref="WebAuthn.GetAsync(string, PublicKeyCredentialDescriptor[], int)"/>,
	/// <see cref="WebAuthn.Verify(PublicKey, CredentialsResponse, string, string, string, bool)"/> checks them and the signature;
	/// after <see cref="WebAuthn.CreateAsync"/>, only a check of the attestation statement in
	/// <see cref="CredentialsResponse.AttestationObject"/> does.
	/// See <see href="https://w3c.github.io/webauthn/#dictionary-client-data"/>.
	/// </remarks>
	/// <example>
	/// <code><![CDATA[
	/// CredentialsResponse response = await WebAuthn.GetAsync(challenge, allowCredentials, 60000);
	///
	/// // Verify checks the type, challenge, origin and cross-origin flag, the RP ID and the signature.
	/// if (!WebAuthn.Verify(publicKey, response, challenge, "https://example.com", "example.com"))
	/// 	throw new UnauthorizedAccessException("Passkey sign-in failed.");
	///
	/// // From here on the values are the ones the authenticator signed.
	/// ClientData clientData = response.ClientData;
	/// ]]></code>
	/// </example>
	[ApiCategory("WebAuthn")]
	public class ClientData
    {
        /// <summary>
        /// This member contains the string "webauthn.create" when creating new credentials, 
        /// and "webauthn.get" when getting an assertion from an existing credential.
        /// </summary>
        /// <remarks>
        /// The purpose of this member is to prevent certain types of signature confusion attacks 
        /// (where an attacker substitutes one legitimate signature for another).
        /// </remarks>
        public string Type { get; set; }

        /// <summary>
        /// This member contains the fully qualified origin of the requester, as provided to the authenticator by the client, 
        /// in the syntax defined by [RFC6454].
        /// </summary>
        public string Origin { get; set; }

        /// <summary>
        /// The challenge returned from the client.
        /// </summary>
        public byte[] Challenge { get; set; }

        /// <summary>
        /// True when the request was made from a cross-origin iframe.
        /// </summary>
        /// <remarks>
        /// See: <see href="https://w3c.github.io/webauthn/#dom-collectedclientdata-crossorigin"/>.
        /// </remarks>
        public bool CrossOrigin { get; set; }

        /// <summary>
        /// The client data in base64 format.
        /// </summary>
        public string Base64 { get; set; }
    }
}
