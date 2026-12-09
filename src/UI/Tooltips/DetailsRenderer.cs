namespace ATSAccessibility.UI.Tooltips {
	/// <summary>
	/// Writes the details of one kind of thing. A renderer takes the game's own typed object and
	/// reads it at the moment it is asked: it keeps nothing between calls. It writes the lines a
	/// sighted player reads in the game's tooltip or panel for that thing and links each line to
	/// the other things it names. The page's first line, the title, is written for it.
	///
	/// Register a new renderer in <see cref="DetailsRenderers"/>.
	/// </summary>
	public abstract class DetailsRenderer {
		public abstract bool Handles(object thing);

		/// <summary>The thing's localized name: the label of a link to it.</summary>
		public abstract string Name(object thing);

		/// <summary>The first line of the thing's page. The name, unless a renderer has more to
		/// say there.</summary>
		public virtual string Title(object thing) => Name(thing);

		/// <summary>What the thing does, on one line, for the lists that name it: for a thing like a
		/// perk, whose name does not say. See <see cref="Details.DoesOf"/>.</summary>
		public virtual string Does(object thing) => null;

		/// <summary>The lines after the title.</summary>
		public abstract void Render(object thing, DetailsDoc doc);

		/// <summary>What the map's quick info key says of the thing, all of it at once and without
		/// the name: what changes first, what it is for last. The whole page, unless a renderer picks.</summary>
		public virtual void Quick(object thing, DetailsDoc doc) => Render(thing, doc);

		/// <summary>What the thing's page is about, for telling two pages apart: the thing
		/// itself, unless several kinds of thing show the same page.</summary>
		public virtual object Identity(object thing) => thing;
	}

	/// <summary>Typed base: a renderer for every thing of type <typeparamref name="T"/>.</summary>
	public abstract class DetailsRenderer<T>: DetailsRenderer {
		public sealed override bool Handles(object thing) => thing is T;
		public sealed override string Name(object thing) => Name((T)thing);
		public sealed override string Title(object thing) => Title((T)thing);
		public sealed override void Render(object thing, DetailsDoc doc) => Render((T)thing, doc);

		protected abstract string Name(T thing);
		protected virtual string Title(T thing) => Name(thing);
		protected abstract void Render(T thing, DetailsDoc doc);
	}
}
