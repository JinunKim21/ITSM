import { Avatar, AvatarFallback, AvatarImage } from "@/components/ui/avatar"
import { cn } from "@/lib/utils"
import { avatarColor, initials } from "@/shared/lib/format"

/**
 * 사람 아바타 — Microsoft 365 프로필 사진(백엔드 Features/Users, GET /api/users/{id}/photo)을 보여 주고,
 * 사진이 없거나(404) 불러오지 못하면 지금처럼 색 동그라미 + 이름 첫 글자.
 * 사진을 불러오는 짧은 동안에도 첫 글자가 보인다(Radix Avatar 동작).
 */
export function UserAvatar({
  userId,
  name,
  className,
  fallbackClassName,
}: {
  userId: number
  name: string
  /** 크기 등(기본 size-6) */
  className?: string
  /** 첫 글자 글씨 크기 등 */
  fallbackClassName?: string
}) {
  return (
    <Avatar size="sm" className={className}>
      <AvatarImage src={`/api/users/${userId}/photo`} alt={name} />
      <AvatarFallback
        style={{ backgroundColor: avatarColor(name), color: "#0B1116" }}
        className={cn("font-bold", fallbackClassName)}
      >
        {initials(name)}
      </AvatarFallback>
    </Avatar>
  )
}
