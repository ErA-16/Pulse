import { Link } from 'react-router-dom'
import type { NotificationResponse } from '../types/api'

interface NotificationListProps {
  notifications: NotificationResponse[]
  onMarkRead: (id: string) => void
}

export function NotificationList({ notifications, onMarkRead }: NotificationListProps) {
  return (
    <div className="space-y-3">
      {notifications.map((notification) => (
        <article
          key={notification.id}
          className={`surface p-4 ${notification.isRead ? 'opacity-70' : 'border-ember/40'}`}
        >
          <div className="flex flex-wrap items-start justify-between gap-3">
            <div>
              <h2 className="font-semibold">{notification.title}</h2>
              <p className="mt-1 text-sm text-muted">{notification.body}</p>
              <p className="mt-1 text-xs text-muted">{new Date(notification.createdAt).toLocaleString()}</p>
              {notification.orderId ? (
                <Link className="mt-2 inline-block text-sm font-semibold text-ember-deep hover:underline" to={`/app/orders/${notification.orderId}`}>
                  Open order
                </Link>
              ) : null}
            </div>
            {!notification.isRead ? (
              <button
                type="button"
                className="button-secondary px-3 py-1.5"
                onClick={() => onMarkRead(notification.id)}
              >
                Mark read
              </button>
            ) : (
              <span className="text-xs text-muted">Read</span>
            )}
          </div>
        </article>
      ))}
    </div>
  )
}
