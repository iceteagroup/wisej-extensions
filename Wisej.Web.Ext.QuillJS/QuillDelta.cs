using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Wisej.Core;

namespace Wisej.Web.Ext.QuillJS
{
	/// <summary>
	/// Represents a Delta object that describes content and formatting changes in the QuillJS editor.
	/// </summary>
	/// <remarks>
	/// A delta is a list of <see cref="QuillOperation"/> items (insert, retain or delete). A delta that contains only
	/// insert operations describes a whole document and can be loaded with <see cref="QuillJSEditor.SetDeltaAsync"/>;
	/// a delta that also contains retain and delete operations describes a change and can be applied with
	/// <see cref="QuillJSEditor.UpdateContent"/>. The delta is serialized to the client as <c>{"ops":[...]}</c>.
	/// </remarks>
	public class QuillDelta : IWisejSerializable
	{
		/// <summary>
		/// Initializes a new empty instance of the <see cref="QuillDelta"/> class.
		/// </summary>
		public QuillDelta() { }

		/// <summary>
		/// Initializes a new instance of the <see cref="QuillDelta"/> class with the specified operations.
		/// </summary>
		/// <param name="operations">The initial operations to add to the delta.</param>
		public QuillDelta(IEnumerable<QuillOperation> operations)
		{
			Operations.AddRange(operations);
		}

		/// <summary>
		/// Returns the list of operations in this delta.
		/// </summary>
		/// <remarks>
		/// The list can be modified directly or through <see cref="Insert(string)"/> and <see cref="Retain(int)"/>.
		/// </remarks>
		/// <example>
		/// Adding a delete operation, which doesn't have a helper method:
		/// <code><![CDATA[
		/// var delta = new QuillDelta();
		/// delta.Retain(10);
		/// delta.Operations.Add(new QuillOperation { Delete = 5 });
		/// this.quillJSEditor1.UpdateContent(delta);
		/// ]]></code>
		/// </example>
		public List<QuillOperation> Operations { get; } = new List<QuillOperation>();

		/// <summary>
		/// Creates a Delta from a JSON string.
		/// </summary>
		internal static QuillDelta Parse(dynamic ops)
		{
			var delta = new QuillDelta();

			foreach (var op in ops)
			{
				var operation = new QuillOperation();

				if (op.insert is DynamicObject embed)
				{
					// images, videos and other embeds are objects, i.e. {"image": "..."}.
					operation.Embed = new Dictionary<string, object>();

					foreach (var member in embed)
					{
						operation.Embed[member.Name] = member.Value;
					}
				}
				else if (op.insert != null)
				{
					operation.Insert = op.insert;
				}

				if (op.delete != null)
					operation.Delete = op.delete;

				if (op.retain != null)
					operation.Retain = op.retain;

				if (op.attributes != null)
				{
					operation.Attributes = new Dictionary<string, object>();

					foreach (var attr in op.attributes)
					{
						operation.Attributes[attr.Name] = attr.Value;
					}
				}

				delta.Operations.Add(operation);
			}

			return delta;
		}

		/// <summary>
		/// Returns the plain text content of this Delta.
		/// </summary>
		/// <returns>The concatenation of the text of all the insert operations; embeds (images, videos) have no text.</returns>
		/// <example>
		/// Reading the plain text of the editor content:
		/// <code><![CDATA[
		/// var delta = await this.quillJSEditor1.GetDeltaAsync();
		/// AlertBox.Show(delta.GetText());
		/// ]]></code>
		/// </example>
		public string GetText()
		{
			return string.Join("", Operations
				.Where(op => op.Insert != null)
				.Select(op => op.Insert));
		}

		/// <summary>
		/// Returns the length of the content in this Delta.
		/// </summary>
		/// <returns>The sum of the lengths of the insert and retain operations; delete operations count as 0.</returns>
		/// <example>
		/// Checking the number of characters in the editor:
		/// <code><![CDATA[
		/// var delta = await this.quillJSEditor1.GetDeltaAsync();
		/// if (delta.Length() > 5000)
		///     AlertBox.Show("The text is too long.");
		/// ]]></code>
		/// </example>
		public int Length()
		{
			return Operations.Sum(op =>
			{
				if (op.Insert != null)
					return op.Insert.Length;
				if (op.Embed != null)
					return 1;
				if (op.Delete.HasValue)
					return 0;
				if (op.Retain.HasValue)
					return op.Retain.Value;
				return 0;
			});
		}

		/// <summary>
		/// Returns a new Delta containing the operations between the <paramref name="start"/> and <paramref name="end"/> positions.
		/// </summary>
		/// <param name="start">The zero-based starting position. The default is 0.</param>
		/// <param name="end">The zero-based position where the slice ends (exclusive), or null to slice to the end.</param>
		/// <returns>A new <see cref="QuillDelta"/>; operations that span the boundaries are split.</returns>
		/// <example>
		/// Extracting the first 100 characters of the content with their formatting:
		/// <code><![CDATA[
		/// var delta = await this.quillJSEditor1.GetDeltaAsync();
		/// var preview = delta.Slice(0, 100);
		/// ]]></code>
		/// </example>
		public QuillDelta Slice(int start = 0, int? end = null)
		{
			var ops = new List<QuillOperation>();
			var index = 0;
			var remaining = Operations.ToList();

			// skip operations before start
			while (index < start && remaining.Any())
			{
				var nextOp = remaining[0];
				var length = nextOp.Length();
				if (index + length <= start)
				{
					index += length;
					remaining.RemoveAt(0);
				}
				else
				{
					var offset = start - index;
					remaining[0] = nextOp.Slice(offset);
					index = start;
				}
			}

			// add operations within range
			if (end == null)
			{
				ops.AddRange(remaining);
			}
			else
			{
				while (index < end && remaining.Any())
				{
					var nextOp = remaining[0];
					var length = nextOp.Length();
					if (index + length <= end)
					{
						index += length;
						ops.Add(nextOp);
						remaining.RemoveAt(0);
					}
					else
					{
						var offset = (int)end - index;
						ops.Add(nextOp.Slice(0, offset));
						index = (int)end;
					}
				}
			}

			return new QuillDelta(ops);
		}

		/// <summary>
		/// Composes this Delta with another Delta.
		/// </summary>
		/// <param name="other">The delta to compose with this delta.</param>
		/// <returns>A new <see cref="QuillDelta"/> combining the operations of both deltas; this instance is not modified.</returns>
		/// <remarks>
		/// The result has the same effect as applying this delta and then the <paramref name="other"/> delta, like the QuillJS
		/// <c>compose()</c> function: when this delta is a document, the result is the changed document. Operations of
		/// different lengths are split, and adjacent operations with the same attributes are joined. An attribute with a null
		/// value in a retain operation of the <paramref name="other"/> delta removes the format from the text of this delta.
		/// </remarks>
		/// <example>
		/// Combining a document with a change that makes the first operation bold:
		/// <code><![CDATA[
		/// var document = new QuillDelta();
		/// document.Insert("Hello");
		/// document.Insert(" World\n");
		///
		/// var bold = new QuillDelta();
		/// bold.Retain(5, new Dictionary<string, object> { { "bold", true } });
		///
		/// var result = document.Compose(bold);
		/// ]]></code>
		/// </example>
		public QuillDelta Compose(QuillDelta other)
		{
			var ops = new List<QuillOperation>();
			var thisReader = new OperationReader(this.Operations);
			var otherReader = new OperationReader(other.Operations);

			while (thisReader.Current != null && otherReader.Current != null)
			{
				if (IsInsert(otherReader.Current))
				{
					// new content has no counterpart in this delta.
					AddOperation(ops, otherReader.Read());
				}
				else if (thisReader.Current.Delete.HasValue)
				{
					// content deleted by this delta has no counterpart in the other delta.
					AddOperation(ops, thisReader.Read());
				}
				else
				{
					// the other delta retains or deletes the content of this delta: take the same length from both.
					var length = Math.Min(thisReader.Remaining, otherReader.Remaining);
					var thisOp = thisReader.Read(length);
					var otherOp = otherReader.Read(length);

					if (otherOp.Retain.HasValue)
					{
						thisOp.Attributes = MergeAttributes(thisOp.Attributes, otherOp.Attributes, thisOp.Retain.HasValue);
						AddOperation(ops, thisOp);
					}
					else if (thisOp.Retain.HasValue)
					{
						// an insert that is deleted just disappears, only retained content still has to be deleted.
						AddOperation(ops, otherOp);
					}
				}
			}

			// add remaining operations
			while (thisReader.Current != null)
				AddOperation(ops, thisReader.Read());
			while (otherReader.Current != null)
				AddOperation(ops, otherReader.Read());

			ops = JoinOperations(ops);

			// a retain without attributes at the end doesn't change anything.
			if (ops.Count > 0 && ops[ops.Count - 1].Retain.HasValue && ops[ops.Count - 1].Attributes == null)
				ops.RemoveAt(ops.Count - 1);

			return new QuillDelta(ops);
		}

		private static bool IsInsert(QuillOperation op)
		{
			return !op.Delete.HasValue && !op.Retain.HasValue;
		}

		// Adds an insert before the deletes at the same position, like QuillJS: the order makes
		// no difference for the content, and inserts that belong together can be joined.
		private static void AddOperation(List<QuillOperation> ops, QuillOperation op)
		{
			var index = ops.Count;
			if (IsInsert(op))
			{
				while (index > 0 && ops[index - 1].Delete.HasValue)
					index--;
			}

			ops.Insert(index, op);
		}

		// Joins the adjacent operations of the same kind that have the same attributes.
		private static List<QuillOperation> JoinOperations(List<QuillOperation> ops)
		{
			var joined = new List<QuillOperation>();

			for (int index = 0, next; index < ops.Count; index = next)
			{
				var op = ops[index];

				next = index + 1;
				while (next < ops.Count && CanJoin(op, ops[next]))
					next++;

				if (next > index + 1)
				{
					var run = ops.GetRange(index, next - index);
					if (op.Insert != null)
						op.Insert = string.Concat(run.Select(item => item.Insert));
					else if (op.Delete.HasValue)
						op.Delete = run.Sum(item => item.Delete);
					else
						op.Retain = run.Sum(item => item.Retain);
				}

				joined.Add(op);
			}

			return joined;
		}

		private static bool CanJoin(QuillOperation a, QuillOperation b)
		{
			if (a.Delete.HasValue && b.Delete.HasValue)
				return true;

			if ((a.Insert != null && b.Insert != null) || (a.Retain.HasValue && b.Retain.HasValue))
			{
				var count = a.Attributes?.Count ?? 0;
				return count == (b.Attributes?.Count ?? 0)
					&& (count == 0 || a.Attributes.All(attr => b.Attributes.TryGetValue(attr.Key, out var value) && Equals(attr.Value, value)));
			}

			return false;
		}

		/// <summary>
		/// Adds an insert operation to this delta.
		/// </summary>
		/// <param name="text">The text to insert.</param>
		/// <remarks>
		/// The text is inserted at the position reached by the preceding operations. A document delta
		/// should end with a new line character ("\n").
		/// </remarks>
		/// <example>
		/// Loading a simple document into the editor:
		/// <code><![CDATA[
		/// var delta = new QuillDelta();
		/// delta.Insert("Meeting notes\n");
		/// await this.quillJSEditor1.SetDeltaAsync(delta);
		/// ]]></code>
		/// </example>
		public void Insert(string text)
		{
			Operations.Add(new QuillOperation { Insert = text });
		}

		/// <summary>
		/// Adds an insert operation with the specified formatting attributes to this delta.
		/// </summary>
		/// <param name="text">The text to insert.</param>
		/// <param name="attributes">The formatting attributes to apply to the inserted text, i.e. "bold" = true, or null.</param>
		/// <remarks>
		/// Attribute names are the QuillJS format names listed in <see cref="QuillFormat.Formats"/>. Line formats
		/// (i.e. "header", "list", "align") must be applied to the new line character that ends the line.
		/// </remarks>
		/// <example>
		/// Building a document with a header and bold text:
		/// <code><![CDATA[
		/// var delta = new QuillDelta();
		/// delta.Insert("Report");
		/// delta.Insert("\n", new Dictionary<string, object> { { QuillFormat.Formats.Header, 1 } });
		/// delta.Insert("Total: ");
		/// delta.Insert("1,250", new Dictionary<string, object> { { QuillFormat.Formats.Bold, true } });
		/// delta.Insert("\n");
		/// await this.quillJSEditor1.SetDeltaAsync(delta);
		/// ]]></code>
		/// </example>
		public void Insert(string text, Dictionary<string, object> attributes)
		{
			Operations.Add(new QuillOperation { Insert = text, Attributes = attributes });
		}

		/// <summary>
		/// Adds a retain operation that skips the specified number of characters without modifying them.
		/// </summary>
		/// <param name="length">The number of characters to retain.</param>
		/// <exception cref="ArgumentException"><paramref name="length"/> is less than or equal to 0.</exception>
		/// <example>
		/// Inserting text after the first 10 characters of the editor content:
		/// <code><![CDATA[
		/// var delta = new QuillDelta();
		/// delta.Retain(10);
		/// delta.Insert("inserted text ");
		/// this.quillJSEditor1.UpdateContent(delta);
		/// ]]></code>
		/// </example>
		public void Retain(int length)
		{
			if (length <= 0)
				throw new ArgumentException("Length must be greater than 0", nameof(length));

			Operations.Add(new QuillOperation { Retain = length });
		}

		/// <summary>
		/// Adds a retain operation that applies the specified formatting attributes to the retained characters.
		/// </summary>
		/// <param name="length">The number of characters to retain.</param>
		/// <param name="attributes">The attributes to apply to the retained characters. Use a null value to remove a format.</param>
		/// <exception cref="ArgumentException"><paramref name="length"/> is less than or equal to 0.</exception>
		/// <exception cref="ArgumentNullException"><paramref name="attributes"/> is null.</exception>
		/// <example>
		/// Making the first 5 characters of the editor content bold:
		/// <code><![CDATA[
		/// var delta = new QuillDelta();
		/// delta.Retain(5, new Dictionary<string, object> { { QuillFormat.Formats.Bold, true } });
		/// this.quillJSEditor1.UpdateContent(delta);
		/// ]]></code>
		/// </example>
		public void Retain(int length, Dictionary<string, object> attributes)
		{
			if (length <= 0)
				throw new ArgumentException("Length must be greater than 0", nameof(length));
			if (attributes == null)
				throw new ArgumentNullException(nameof(attributes));

			Operations.Add(new QuillOperation { Retain = length, Attributes = attributes });
		}

		// A null value in b removes the format: from inserted content now (keepNulls = false),
		// from retained content when the composed delta is applied (keepNulls = true).
		private static Dictionary<string, object> MergeAttributes(Dictionary<string, object> a, Dictionary<string, object> b, bool keepNulls)
		{
			var merged = a != null ? new Dictionary<string, object>(a) : new Dictionary<string, object>();
			if (b != null)
			{
				foreach (var kvp in b)
				{
					if (kvp.Value == null && !keepNulls)
						merged.Remove(kvp.Key);
					else
						merged[kvp.Key] = kvp.Value;
				}
			}
			return merged.Count > 0 ? merged : null;
		}

		// Reads the operations of a delta in pieces of the requested length.
		private class OperationReader
		{
			private readonly List<QuillOperation> operations;
			private int index = -1;
			private int offset;

			public OperationReader(List<QuillOperation> operations)
			{
				this.operations = operations;
				MoveNext();
			}

			// The operation to read next, or null at the end.
			public QuillOperation Current => this.index < this.operations.Count ? this.operations[this.index] : null;

			// The length of the part of the current operation that has not been read yet.
			public int Remaining => this.Current.Length() - this.offset;

			// Returns a copy of the next part of the current operation, or of all that remains of it.
			public QuillOperation Read(int? length = null)
			{
				var end = this.offset + (length ?? this.Remaining);
				var op = this.Current.Slice(this.offset, end);

				this.offset = end;
				if (this.Remaining == 0)
					MoveNext();

				return op;
			}

			private void MoveNext()
			{
				this.offset = 0;

				// operations without content would never be used up.
				do { this.index++; }
				while (this.Current?.Length() <= 0);
			}
		}

		#region IWisejSerializable

		bool IWisejSerializable.Serialize(TextWriter writer, WisejSerializerOptions options)
		{
			options |= WisejSerializerOptions.IgnoreNulls;
			writer.Write("{\"ops\":");
			writer.Write(JSON.Stringify(this.Operations, options));
			writer.Write("}");

			return true;
		}

		#endregion
	}

	/// <summary>
	/// Represents a single operation in a Delta.
	/// </summary>
	/// <remarks>
	/// An operation is either an insert (<see cref="Insert"/> for text, <see cref="Embed"/> for an image or a video), a delete
	/// (<see cref="Delete"/>) or a retain (<see cref="Retain"/>); only one of them should be set. <see cref="Attributes"/> applies to
	/// insert and retain operations.
	/// </remarks>
	public class QuillOperation : IWisejSerializable
	{
		/// <summary>
		/// Returns or sets the text to insert.
		/// </summary>
		public string Insert { get; set; }

		/// <summary>
		/// Returns or sets the embed to insert, i.e. an image or a video, or null if this operation doesn't insert an embed.
		/// </summary>
		/// <remarks>
		/// The dictionary has one entry: the key is the name of the embed format (see <see cref="QuillFormat.Formats"/>)
		/// and the value is its content, i.e. the URL of the image. An embed counts as one character.
		/// </remarks>
		/// <example>
		/// Inserting an image after the first 10 characters of the editor content:
		/// <code><![CDATA[
		/// var delta = new QuillDelta();
		/// delta.Retain(10);
		/// delta.Operations.Add(new QuillOperation
		/// {
		///     Embed = new Dictionary<string, object> { { QuillFormat.Formats.Image, "https://example.com/logo.png" } }
		/// });
		/// this.quillJSEditor1.UpdateContent(delta);
		/// ]]></code>
		/// </example>
		public Dictionary<string, object> Embed { get; set; }

		/// <summary>
		/// Returns or sets the number of characters to delete, or null if this is not a delete operation.
		/// </summary>
		public int? Delete { get; set; }

		/// <summary>
		/// Returns or sets the number of characters to retain, or null if this is not a retain operation.
		/// </summary>
		public int? Retain { get; set; }

		/// <summary>
		/// Returns or sets the formatting attributes, or null.
		/// </summary>
		/// <remarks>
		/// The keys are QuillJS format names (see <see cref="QuillFormat.Formats"/>) and the values are the format values,
		/// i.e. true for "bold", "#ff0000" for "color" or 2 for "header".
		/// </remarks>
		/// <example>
		/// Creating a red, bold insert operation:
		/// <code><![CDATA[
		/// var op = new QuillOperation
		/// {
		///     Insert = "Warning",
		///     Attributes = new Dictionary<string, object>
		///     {
		///         { QuillFormat.Formats.Bold, true },
		///         { QuillFormat.Formats.Color, "#ff0000" }
		///     }
		/// };
		/// ]]></code>
		/// </example>
		public Dictionary<string, object> Attributes { get; set; }

		/// <summary>
		/// Returns the length of this operation.
		/// </summary>
		/// <returns>The length of the inserted text, 1 for an embed, or the number of deleted or retained characters, or 0 if nothing is set.</returns>
		/// <example>
		/// Counting the characters inserted by a delta:
		/// <code><![CDATA[
		/// int inserted = delta.Operations.Where(op => op.Insert != null).Sum(op => op.Length());
		/// ]]></code>
		/// </example>
		public int Length()
		{
			if (Insert != null)
				return Insert.Length;
			if (Embed != null)
				return 1;
			if (Delete.HasValue)
				return Delete.Value;
			if (Retain.HasValue)
				return Retain.Value;

			return 0;
		}

		/// <summary>
		/// Creates a slice of this operation.
		/// </summary>
		/// <param name="start">The zero-based starting position within the operation. The default is 0.</param>
		/// <param name="end">The position where the slice ends (exclusive), or null to slice to the end of the operation.</param>
		/// <returns>A new <see cref="QuillOperation"/> of the same kind with a copy of the <see cref="Attributes"/>.</returns>
		/// <example>
		/// Taking the first 3 characters of an insert operation:
		/// <code><![CDATA[
		/// var op = new QuillOperation { Insert = "Hello" };
		/// var first = op.Slice(0, 3); // Insert = "Hel"
		/// ]]></code>
		/// </example>
		public QuillOperation Slice(int start = 0, int? end = null)
		{
			end = end ?? Length();
			var slicedOp = new QuillOperation
			{
				Attributes = Attributes != null ? new Dictionary<string, object>(Attributes) : null
			};

			if (Insert != null)
			{
				slicedOp.Insert = Insert.Substring(start, (int)end - start);
			}
			else if (Embed != null)
			{
				if (end > start)
					slicedOp.Embed = new Dictionary<string, object>(Embed);
			}
			else if (Delete.HasValue)
			{
				slicedOp.Delete = end - start;
			}
			else if (Retain.HasValue)
			{
				slicedOp.Retain = end - start;
			}

			return slicedOp;
		}

		#region IWisejSerializable

		bool IWisejSerializable.Serialize(TextWriter writer, WisejSerializerOptions options)
		{
			if (Insert != null || Embed == null)
				return false;

			// QuillJS expects the embed as the value of the insert.
			var op = new DynamicObject();
			op["Insert"] = Embed;
			op["Delete"] = Delete;
			op["Retain"] = Retain;
			op["Attributes"] = Attributes;
			writer.Write(JSON.Stringify(op, options));

			return true;
		}

		#endregion
	}
}
