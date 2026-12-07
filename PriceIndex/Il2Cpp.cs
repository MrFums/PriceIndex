using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Il2CppInterop.Runtime;
using Il2CppInterop.Runtime.InteropTypes;
using Il2CppInterop.Runtime.InteropTypes.Arrays;
using UnityEngine;

namespace PriceIndex
{
    internal static class Il2Cpp
    {
        public static IEnumerable<T> Items<T>(Il2CppSystem.Collections.Generic.IEnumerable<T> source) where T : Il2CppObjectBase
        {
            if (source == null)
                yield break;

            var enumerator = source.GetEnumerator();
            var plain = enumerator.Cast<Il2CppSystem.Collections.IEnumerator>();
            while (plain.MoveNext())
                yield return enumerator.Current;
        }

        public static bool Same(Il2CppObjectBase a, Il2CppObjectBase b)
        {
            if (a == null || b == null)
                return a == null && b == null;
            return a.Pointer == b.Pointer;
        }

        public static IntPtr Key(Il2CppObjectBase obj)
        {
            return obj == null ? IntPtr.Zero : obj.Pointer;
        }

        public static bool Alive(UnityEngine.Object obj)
        {
            return obj != null && obj.Pointer != IntPtr.Zero && obj;
        }

        public static GameObject NewObject(string name, params Type[] components)
        {
            var types = new Il2CppReferenceArray<Il2CppSystem.Type>(components.Length);
            for (int i = 0; i < components.Length; i++)
                types[i] = Il2CppType.From(components[i]);
            return new GameObject(name, types);
        }

        public static T Add<T>(GameObject go) where T : Component
        {
            Component added = go.AddComponent(Il2CppType.Of<T>());
            return added == null ? null : added.TryCast<T>();
        }

        public static RectTransform Rect(Component component)
        {
            return component == null ? null : component.transform.TryCast<RectTransform>();
        }

        public static Color32 Rgba(byte r, byte g, byte b, byte a)
        {
            Color32 colour = default;
            colour.r = r;
            colour.g = g;
            colour.b = b;
            colour.a = a;
            return colour;
        }

        public static Color Colour(float r, float g, float b, float a)
        {
            Color result = default;
            result.r = r;
            result.g = g;
            result.b = b;
            result.a = a;
            return result;
        }

        public static Color ToColor(Color32 colour)
        {
            Color result = default;
            result.r = colour.r / 255f;
            result.g = colour.g / 255f;
            result.b = colour.b / 255f;
            result.a = colour.a / 255f;
            return result;
        }

        public static bool Equal(Color a, Color b)
        {
            return a.r == b.r && a.g == b.g && a.b == b.b && a.a == b.a;
        }

        public static Vector2 V2(float x, float y)
        {
            Vector2 v = default;
            v.x = x;
            v.y = y;
            return v;
        }
    }

    internal sealed class MainThreadContext : SynchronizationContext
    {
        private readonly ConcurrentQueue<(SendOrPostCallback, object)> _queue = new ConcurrentQueue<(SendOrPostCallback, object)>();
        private readonly int _thread = Environment.CurrentManagedThreadId;

        public override void Post(SendOrPostCallback d, object state)
        {
            _queue.Enqueue((d, state));
        }

        public override void Send(SendOrPostCallback d, object state)
        {
            if (Environment.CurrentManagedThreadId == _thread)
            {
                d(state);
                return;
            }

            using (var done = new ManualResetEventSlim())
            {
                Exception error = null;
                Post(_ =>
                {
                    try
                    {
                        d(state);
                    }
                    catch (Exception e)
                    {
                        error = e;
                    }
                    finally
                    {
                        done.Set();
                    }
                }, null);
                done.Wait();
                if (error != null)
                    throw new AggregateException(error);
            }
        }

        public override SynchronizationContext CreateCopy()
        {
            return this;
        }

        public void Pump()
        {
            int count = _queue.Count;
            while (count-- > 0 && _queue.TryDequeue(out var item))
            {
                try
                {
                    item.Item1(item.Item2);
                }
                catch (Exception e)
                {
                    Plugin.Log.LogError(e);
                }
            }
        }
    }

    internal static class MainThread
    {
        private static MainThreadContext _context;
        private static readonly List<Action> Polls = new List<Action>();

        public static void Pump()
        {
            if (_context == null)
                _context = new MainThreadContext();
            if (SynchronizationContext.Current != _context)
                SynchronizationContext.SetSynchronizationContext(_context);

            for (int i = Polls.Count - 1; i >= 0; i--)
            {
                Action poll = Polls[i];
                Polls.RemoveAt(i);
                poll();
            }

            _context.Pump();
        }

        public static Task<T> Await<T>(Il2CppSystem.Threading.Tasks.Task<T> task)
        {
            if (task == null)
                return Task.FromException<T>(new InvalidOperationException("the game returned no task"));

            var source = new TaskCompletionSource<T>();

            void Poll()
            {
                try
                {
                    if (!task.IsCompleted)
                    {
                        Polls.Add(Poll);
                        return;
                    }

                    if (task.IsFaulted)
                        source.TrySetException(new InvalidOperationException("the game's request failed"));
                    else if (task.IsCanceled)
                        source.TrySetCanceled();
                    else
                        source.TrySetResult(task.Result);
                }
                catch (Exception e)
                {
                    source.TrySetException(e);
                }
            }

            Poll();
            return source.Task;
        }
    }
}
