import { useState } from 'react'
import * as Popover from '@radix-ui/react-popover'
import { Plus } from 'lucide-react'
import type { LessonStudentEventType } from '@/features/teacher/types'
import { Button, Input } from '@/shared/ui'
import { cn } from '@/shared/utils/cn'

const EVENT_OPTIONS: readonly {
  type: LessonStudentEventType
  label: string
  toneClass: string
}[] = [
  {
    type: 'GOOD_WORD',
    label: 'מילה טובה',
    toneClass: 'border-status-active-dot/40 bg-status-active-bg text-status-active-text',
  },
  {
    type: 'DISRUPTION',
    label: 'הפרעה בשיעור',
    toneClass: 'border-status-rejected-dot/40 bg-status-rejected-bg text-status-rejected-text',
  },
  {
    type: 'NO_HOMEWORK',
    label: 'אי הכנת שיעורי בית',
    toneClass: 'border-status-pending-dot/40 bg-status-pending-bg text-status-pending-text',
  },
  {
    type: 'LEFT_EARLY',
    label: 'יציאה מוקדמת',
    toneClass: 'border-border-card bg-nav-active text-ink',
  },
]

export interface AddLessonEventPopoverProps {
  studentName: string
  disabled?: boolean
  onAdd: (payload: { type: LessonStudentEventType; note?: string }) => void
}

export function AddLessonEventPopover({
  studentName,
  disabled = false,
  onAdd,
}: AddLessonEventPopoverProps) {
  const [open, setOpen] = useState(false)
  const [selectedType, setSelectedType] =
    useState<LessonStudentEventType>('GOOD_WORD')
  const [note, setNote] = useState('')

  const handleSubmit = () => {
    onAdd({
      type: selectedType,
      note: note.trim() || undefined,
    })
    setNote('')
    setSelectedType('GOOD_WORD')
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
            הוספת אירוע שיעור
          </p>
          <p className="mt-0.5 text-[12px] text-muted">{studentName}</p>

          <div className="mt-3 grid grid-cols-2 gap-1.5">
            {EVENT_OPTIONS.map((option) => {
              const isSelected = option.type === selectedType
              return (
                <button
                  key={option.type}
                  type="button"
                  onClick={() => setSelectedType(option.type)}
                  className={cn(
                    'rounded-menu-item border px-2.5 py-2 text-[12px] font-medium transition-colors',
                    isSelected
                      ? option.toneClass
                      : 'border-border-input bg-canvas text-ink hover:bg-row-hover',
                  )}
                >
                  {option.label}
                </button>
              )
            })}
          </div>

          <div className="mt-3">
            <Input
              value={note}
              onChange={(event) => setNote(event.target.value)}
              placeholder="הערה קצרה (אופציונלי)..."
              aria-label="הערה לאירוע שיעור"
            />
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
              הוספת אירוע
            </Button>
          </div>
        </Popover.Content>
      </Popover.Portal>
    </Popover.Root>
  )
}
