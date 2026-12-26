using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Linq;

namespace Svg.Transforms
{
    [TypeConverter(typeof(SvgTransformConverter))]
    public partial class SvgTransformCollection : List<SvgTransform>
    {
        private void AddItem(SvgTransform item)
        {
            base.Add(item);
        }

        public new void Add(SvgTransform item)
        {
            AddItem(item);
            OnTransformChanged();
        }

        public new void AddRange(IEnumerable<SvgTransform> collection)
        {
            base.AddRange(collection);
            OnTransformChanged();
        }

        public new void Remove(SvgTransform item)
        {
            base.Remove(item);
            OnTransformChanged();
        }

        public new void RemoveAt(int index)
        {
            base.RemoveAt(index);
            OnTransformChanged();
        }

        public override bool Equals(object obj)
        {
            if (Count == 0 && Count == base.Count) // default will be an empty list
                return true;
            return base.Equals(obj);
        }

        public override int GetHashCode()
        {
            return base.GetHashCode();
        }

        public new SvgTransform this[int i]
        {
            get { return base[i]; }
            set
            {
                var oldVal = base[i];
                base[i] = value;
                if (oldVal != value)
                    OnTransformChanged();
            }
        }

        /// <summary>
        /// Fired when an SvgTransform has changed
        /// </summary>
        public event EventHandler<AttributeEventArgs> TransformChanged;

        protected void OnTransformChanged()
        {
            var handler = TransformChanged;
            if (handler != null)
                handler(this, new AttributeEventArgs { Attribute = "transform", Value = this });
        }

        public override string ToString()
        {
            if (Count < 1)
                return string.Empty;
            return string.Join(" ", (from t in this select t.ToString()).ToArray());
        }
    }
}
