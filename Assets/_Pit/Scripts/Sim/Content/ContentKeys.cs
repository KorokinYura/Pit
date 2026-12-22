#nullable enable
using System;
using System.Collections.Generic;
using Unity.Collections;
using Unity.Entities;

namespace Pit.Sim.Content
{
    /// <summary>
    /// The key and id rules every content area shares when baking: collecting a kind's ids, sorting definitions by id,
    /// resolving references to known ids and turning keys into the blob's fixed strings.
    /// </summary>
    internal sealed class ContentKeys
    {
        /// <summary>Each skill once: a repeat would put one skill into two skill bar slots, which the bar never allows.</summary>
        public void BuildSkillIds(ref BlobBuilder builder, ref BlobArray<ContentId> target, List<string> skillKeys, KnownIds ids, string ownerKey)
        {
            var listed = new HashSet<ContentId>();
            var array = builder.Allocate(ref target, skillKeys.Count);
            for (int s = 0; s < skillKeys.Count; s++)
            {
                array[s] = ResolveRequired(skillKeys[s], ids.Skills, "skill", ownerKey);
                if (!listed.Add(array[s]))
                {
                    throw new ArgumentException($"'{ownerKey}' lists skill '{skillKeys[s]}' twice.");
                }
            }
        }

        /// <summary>The blob keeps the key for display, so it must fit a fixed string.</summary>
        public FixedString64Bytes ToFixedKey(string key)
        {
            RejectLongKey(key);
            return new FixedString64Bytes(key);
        }

        /// <summary>
        /// Rejects a key over 61 UTF-8 bytes with its name. The limit applies to every content key (skills, effects and
        /// recipes too), which costs nothing: <see cref="ContentId"/> hashes a fixed string and rejects them anyway.
        /// </summary>
        private void RejectLongKey(string key)
        {
            var fixedKey = new FixedString64Bytes();
            if (fixedKey.CopyFrom(key) != CopyError.None)
            {
                throw new ArgumentOutOfRangeException(nameof(key), $"The key '{key}' is longer than {fixedKey.Capacity} UTF-8 bytes.");
            }
        }

        public HashSet<ContentId> CollectIds<T>(List<T> definitions, Func<T, string> keyOf, string kind)
        {
            var ids = new HashSet<ContentId>();
            foreach (var definition in definitions)
            {
                var key = keyOf(definition);
                RejectLongKey(key);
                var id = new ContentId(key);
                if (id.IsNone)
                {
                    throw new ArgumentException($"The {kind} key '{key}' hashes to 0, which means \"none\"; rename it.");
                }

                if (!ids.Add(id))
                {
                    throw new ArgumentException($"Duplicate {kind} id for key '{key}'.");
                }
            }

            return ids;
        }

        public List<T> SortById<T>(List<T> definitions, Func<T, string> keyOf)
        {
            var sorted = new List<T>(definitions);
            sorted.Sort((a, b) => new ContentId(keyOf(a)).Value.CompareTo(new ContentId(keyOf(b)).Value));
            return sorted;
        }

        public ContentId ResolveRequired(string key, HashSet<ContentId> knownIds, string kind, string ownerKey)
        {
            if (string.IsNullOrEmpty(key))
            {
                throw new KeyNotFoundException($"'{ownerKey}' is missing a required {kind} reference.");
            }

            return Resolve(key, knownIds, kind, ownerKey);
        }

        public ContentId ResolveOptional(string? key, HashSet<ContentId> knownIds, string kind, string ownerKey)
        {
            return string.IsNullOrEmpty(key) ? default : Resolve(key!, knownIds, kind, ownerKey);
        }

        private ContentId Resolve(string key, HashSet<ContentId> knownIds, string kind, string ownerKey)
        {
            var id = new ContentId(key);
            if (!knownIds.Contains(id))
            {
                throw new KeyNotFoundException($"'{ownerKey}' references unknown {kind} '{key}'.");
            }

            return id;
        }
    }
}
