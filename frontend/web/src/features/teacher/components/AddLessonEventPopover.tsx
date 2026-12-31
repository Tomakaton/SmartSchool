import { useState } from 'react'
import * as Popover from '@radix-ui/react-popover'
import { Plus } from 'lucide-react'
import type { LessonEventType } from '@/shared/api'
import { Button } from '@/shared/ui'
import { cn } from '@/shared/utils/cn'

const EVENT_OPTIONS: readonly {
  type: LessonEventType
  label: string
  description: string
  toneClass: string
}[] = [
  {
    type: 'LATE',
    label: 'איחור',
    description: 'התלמיד הגיע לאחר תחילת השיעור',
    toneClass:
      'border-status-pending-dot/40 bg-status-pending-bg text-status-pending-text',
  },
  {
    type: 'ABSENT',
    label: 'חיסור',
    description: 'התלמיד לא נכח בשיעור',
    toneClass:
      'border-status-rejected-dot/40 bg-status-rejected-bg text-status-rejected-text',
  },
]

export interface AddLessonEventPopoverProps {
  studentName: string
  currentType?: LessonEventType
  disabled?: boolean
  onSelect: (type: LessonEventType) => void
}

export function AddLessonEventPopover({
  studentName,
  currentType,
  disabled = false,
  onSelect,
}: AddLessonEventPopoverProps) {
  const [open, setOpen] = useState(false)
  const [selectedType, setSelectedType] = useState<LessonEventType>(
    currentType ?? 'LATE',
  )

  const handleSubmit = () => {
    onSelect(selectedType)
    setOpen(false)
  }

  return (
    <Popover.Root open={open} onOpenChange={setOpen}>
      <Popover.Trigger asChild>
        <Button
          variant="secondary"
          size="sm"
          disabled={disabled}
          aria-label={`הוספת אירוע שיעור עבור ${studentName}`}
        >
          <Plus size={14} strokeWidth={1.75} aria-hidden="true" />
          אירוע
        </Button>
      </Popover.Trigger>

      <Popover.Portal>
        <Popover.Content
          dir="rtl"
          align="end"
          sideOffset={8}
          className="z-50 w-72 rounded-menu border border-border-card bg-canvas p-4 shadow-menu focus:outline-none"
        >
          <p className="text-[14px] font-semibold text-ink">
            רישום אירוע שיעור
          </p>
          <p className="mt-0.5 text-[12px] text-muted">{studentName}</p>

          <div className="mt-3 flex flex-col gap-2">
            {EVENT_OPTIONS.map((option) => {
              const isSelected = option.type === selectedType
              return (
                <button
                  key={option.type}
                  type="button"
                  onClick={() => setSelectedType(option.type)}
                  className={cn(
                    'flex flex-col items-start rounded-menu-item border px-3 py-2 text-start transition-colors',
                    isSelected
                      ? option.toneClass
                      : 'border-border-input bg-canvas text-ink hover:bg-row-hover',
                  )}
                >
                  <span className="text-[13px] font-semibold">
                    {option.label}
                  </span>
                  <span className="mt-0.5 text-[11px] opacity-80">
                    {option.description}
                  </span>
                </button>
              )
            })}
          </div>

          <div className="mt-3 flex items-center justify-end gap-2">
            <Button
              variant="ghost"
              size="sm"
              onClick={() => setOpen(false)}
            >
              ביטול
            </Button>
            <Button size="sm" onClick={handleSubmit}>
              שמירת אירוע
            </Button>
          </div>
        </Popover.Content>
      </Popover.Portal>
    </Popover.Root>
  )
}
