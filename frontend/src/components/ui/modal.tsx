import * as Dialog from '@radix-ui/react-dialog';
import type { ReactNode } from 'react';
import { Button } from './button';

export function Modal({ title, children, onClose }: { title: string; children: ReactNode; onClose: () => void }) {
  return <Dialog.Root open onOpenChange={open => { if (!open) onClose(); }}>
    <Dialog.Portal>
      <Dialog.Overlay data-dialog-overlay className="fixed inset-0 z-30 bg-black/60" />
      <Dialog.Content data-dialog-content className="fixed left-1/2 top-1/2 z-40 max-h-[90vh] w-[calc(100%-2rem)] max-w-xl -translate-x-1/2 -translate-y-1/2 overflow-auto rounded-xl border border-border bg-card p-5 shadow-xl">
        <div data-no-print className="mb-4 flex items-center justify-between gap-3"><Dialog.Title className="font-semibold">{title}</Dialog.Title><Dialog.Close asChild><Button variant="outline" aria-label="Cerrar">Cerrar</Button></Dialog.Close></div>
        <Dialog.Description className="sr-only">{title} de YOVI Market</Dialog.Description>
        {children}
      </Dialog.Content>
    </Dialog.Portal>
  </Dialog.Root>;
}
