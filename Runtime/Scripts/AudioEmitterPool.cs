using H2V.ExtensionsCore.ObjectPool;

namespace H2V.AudioManager
{
    public class AudioEmitterPool : BaseObjectPool<AudioEmitter>
    {
        protected override AudioEmitter OnCreateItem()
        {
            AudioEmitter emitter = base.OnCreateItem();
            emitter.Pool = this;
            emitter.EnsureAudioSource();
            return emitter;
        }

        protected override void OnGetItem(AudioEmitter item)
        {
            base.OnGetItem(item);
            item.OnTakenFromPool();
        }

        protected override void OnReleaseItem(AudioEmitter item)
        {
            item.OnReturnedToPool();
            base.OnReleaseItem(item);
        }
    }
}
