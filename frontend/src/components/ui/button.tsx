import type { ComponentProps } from 'react';
import { cva, type VariantProps } from 'class-variance-authority';
import { cn } from '@/utils';

const buttonVariants = cva('inline-flex min-h-9 cursor-pointer items-center justify-center gap-2 rounded-lg px-3 py-2 text-sm font-semibold transition-colors hover:opacity-85 disabled:pointer-events-none disabled:opacity-45', {
  variants: { variant: { default: 'bg-primary text-primary-foreground', outline: 'border border-border bg-card text-foreground' } },
  defaultVariants: { variant: 'default' },
});

export function Button({ className, variant, type = 'button', ...props }: ComponentProps<'button'> & VariantProps<typeof buttonVariants>) {
  return <button type={type} className={cn(buttonVariants({ variant, className }))} {...props} />;
}
