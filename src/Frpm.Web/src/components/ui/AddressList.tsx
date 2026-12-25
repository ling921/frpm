import React, { useEffect, useLayoutEffect, useRef, useState } from 'react';
import { createPortal } from 'react-dom';
import { Check, Copy, ChevronDown } from 'lucide-react';
import { toast } from 'sonner';

interface PopoverPos {
  left: number;
  top?: number;
  bottom?: number;
  maxHeight: number;
}

export function AddressList({
  addresses,
  maxInline = 2,
}: {
  addresses: string[];
  maxInline?: number;
}) {
  const [expanded, setExpanded] = useState(false);
  const [copied, setCopied] = useState<string | null>(null);
  const [pos, setPos] = useState<PopoverPos | null>(null);
  const triggerRef = useRef<HTMLButtonElement>(null);
  const popoverRef = useRef<HTMLDivElement>(null);

  const updatePosition = () => {
    const el = triggerRef.current;
    if (!el) return;
    const rect = el.getBoundingClientRect();
    const popoverWidth = 288;
    const margin = 12;
    const gap = 6;
    const spaceBelow = window.innerHeight - rect.bottom - margin;
    const spaceAbove = rect.top - margin;
    const openUpward = spaceBelow < 240 && spaceAbove > spaceBelow;

    const left = Math.max(
      margin,
      Math.min(rect.left, window.innerWidth - popoverWidth - margin),
    );

    if (openUpward) {
      setPos({
        left,
        bottom: window.innerHeight - rect.top + gap,
        maxHeight: Math.min(280, Math.max(120, spaceAbove - gap)),
      });
    } else {
      setPos({
        left,
        top: rect.bottom + gap,
        maxHeight: Math.min(280, Math.max(120, spaceBelow - gap)),
      });
    }
  };

  useLayoutEffect(() => {
    if (!expanded) return;
    updatePosition();
  }, [expanded]);

  useEffect(() => {
    if (!expanded) return;
    const onClickOutside = (e: MouseEvent) => {
      const target = e.target as Node;
      if (
        triggerRef.current?.contains(target) ||
        popoverRef.current?.contains(target)
      ) {
        return;
      }
      setExpanded(false);
    };
    const onKey = (e: KeyboardEvent) => {
      if (e.key === 'Escape') setExpanded(false);
    };
    const onScrollOrResize = () => updatePosition();

    document.addEventListener('mousedown', onClickOutside);
    window.addEventListener('keydown', onKey);
    window.addEventListener('scroll', onScrollOrResize, true);
    window.addEventListener('resize', onScrollOrResize);
    return () => {
      document.removeEventListener('mousedown', onClickOutside);
      window.removeEventListener('keydown', onKey);
      window.removeEventListener('scroll', onScrollOrResize, true);
      window.removeEventListener('resize', onScrollOrResize);
    };
  }, [expanded]);

  if (addresses.length === 0) {
    return <span className="text-xs text-ink-muted">—</span>;
  }

  const copyOne = async (value: string) => {
    try {
      await navigator.clipboard.writeText(value);
      setCopied(value);
      toast.success(`已复制 ${value}`);
      window.setTimeout(() => setCopied((prev) => (prev === value ? null : prev)), 1500);
    } catch {
      toast.error('复制失败');
    }
  };

  if (addresses.length === 1) {
    const addr = addresses[0];
    const isCopied = copied === addr;
    return (
      <button
        type="button"
        onClick={() => copyOne(addr)}
        className="inline-flex items-center gap-1.5 font-mono text-xs text-ink-secondary hover:text-accent transition-colors cursor-pointer max-w-[280px]"
        title={`点击复制 ${addr}`}
      >
        <span className="truncate">{addr}</span>
        {isCopied ? (
          <Check className="w-3 h-3 shrink-0 text-running" />
        ) : (
          <Copy className="w-3 h-3 shrink-0 opacity-70" />
        )}
      </button>
    );
  }

  const inline = addresses.slice(0, maxInline);
  const overflowCount = addresses.length - inline.length;

  return (
    <div className="flex items-center gap-1.5 flex-wrap max-w-[340px]">
      {inline.map((addr) => {
        const isCopied = copied === addr;
        return (
          <button
            key={addr}
            type="button"
            onClick={() => copyOne(addr)}
            title={`点击复制 ${addr}`}
            className="inline-flex items-center gap-1 px-2 py-0.5 rounded-md bg-subtle border border-line hover:border-accent/50 hover:text-accent font-mono text-[11px] text-ink-secondary transition-colors cursor-pointer max-w-[160px]"
          >
            <span className="truncate">{addr}</span>
            {isCopied ? (
              <Check className="w-2.5 h-2.5 shrink-0 text-running" />
            ) : (
              <Copy className="w-2.5 h-2.5 shrink-0 opacity-60" />
            )}
          </button>
        );
      })}

      {overflowCount > 0 && (
        <button
          ref={triggerRef}
          type="button"
          onClick={() => setExpanded((v) => !v)}
          className="inline-flex items-center gap-0.5 px-2 py-0.5 rounded-md bg-accent/10 border border-accent/25 text-accent text-[11px] font-medium hover:bg-accent/15 transition-colors cursor-pointer"
          title="查看全部域名"
        >
          <span>+{overflowCount}</span>
          <ChevronDown className={`w-3 h-3 transition-transform ${expanded ? 'rotate-180' : ''}`} />
        </button>
      )}

      {expanded &&
        pos &&
        createPortal(
          <div
            ref={popoverRef}
            style={{
              position: 'fixed',
              left: pos.left,
              top: pos.top,
              bottom: pos.bottom,
              width: 288,
            }}
            className="z-50 bg-surface border border-line-strong rounded-xl shadow-2xl p-2 flex flex-col"
          >
            <div className="flex items-center justify-between px-2 py-1 border-b border-line mb-1 shrink-0">
              <span className="text-[11px] font-medium text-ink-muted">
                全部地址 ({addresses.length})
              </span>
              <button
                type="button"
                onClick={() => copyOne(addresses.join('\n'))}
                className="text-[11px] text-accent hover:underline cursor-pointer"
              >
                复制全部
              </button>
            </div>
            <div
              style={{ maxHeight: pos.maxHeight - 36 }}
              className="overflow-y-auto space-y-0.5"
            >
              {addresses.map((addr) => {
                const isCopied = copied === addr;
                return (
                  <button
                    key={addr}
                    type="button"
                    onClick={() => copyOne(addr)}
                    className="w-full flex items-center justify-between gap-2 px-2 py-1.5 rounded-lg hover:bg-subtle font-mono text-xs text-ink transition-colors cursor-pointer text-left"
                  >
                    <span className="truncate">{addr}</span>
                    {isCopied ? (
                      <Check className="w-3.5 h-3.5 shrink-0 text-running" />
                    ) : (
                      <Copy className="w-3.5 h-3.5 shrink-0 text-ink-muted" />
                    )}
                  </button>
                );
              })}
            </div>
          </div>,
          document.body,
        )}
    </div>
  );
}
