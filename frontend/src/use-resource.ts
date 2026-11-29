import { useEffect, useState } from 'react';
import { api } from './api';

export function useResource<T>(path: string, initial: T, interval?: number) {
  const [data, setData] = useState(initial);
  const [error, setError] = useState('');
  const [loading, setLoading] = useState(true);
  const [revision, setRevision] = useState(0);
  useEffect(() => {
    let active = true;
    let timer: ReturnType<typeof setTimeout>;
    async function load() {
      try {
        const result = await api<T>(path);
        if (active) { setData(result); setError(''); }
      } catch (failure) {
        if (active) setError(failure instanceof Error ? failure.message : 'Conexión no disponible.');
      } finally {
        if (active) {
          setLoading(false);
          if (interval) timer = setTimeout(load, interval);
        }
      }
    }
    void load();
    return () => { active = false; clearTimeout(timer); };
  }, [path, interval, revision]);
  return { data, error, loading, reload: () => setRevision(value => value + 1) };
}
